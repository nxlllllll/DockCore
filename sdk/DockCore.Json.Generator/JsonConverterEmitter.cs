using System.Globalization;
using DockCore.Json.Generator.Analysis;
using DockCore.Json.Generator.Models;
using Microsoft.CodeAnalysis.CSharp;

namespace DockCore.Json.Generator;

/// <summary>Превращает определения контракта в методы чтения и записи вложенного Converter.</summary>
internal sealed class JsonConverterEmitter(JsonContractIndex contracts, bool isVariant)
{
    private readonly List<string> _methods = new List<string>();
    private readonly List<string> _fieldTypes = [];
    private int _nextId;

    internal static string Render(
        JsonContractModel contract,
        JsonSourceModel source,
        JsonContractIndex contracts)
    {
        object[] parents = contracts.GetParents(targetKey: contract.TargetKey)
            .Select(selector: DescribeParent).ToArray();
        object? externalParent = null;
        if (contracts.FindParent(targetKey: contract.TargetKey) is { IsExternal: true } parent)
            externalParent = DescribeParent(parent: parent);

        JsonConverterEmitter emitter = new JsonConverterEmitter(contracts: contracts, isVariant: parents.Length > 0);
        List<object> wrappers = new List<object>();
        if (parents.Length > 0)
            wrappers.Add(item: new { Access = "internal static", Name = "Content", Method = "Variant" });

        switch (contract.Definition)
        {
            case JsonObjectModel model:
                string factory = emitter.EmitObject(model: model, target: contract.TargetType, fallback: false);
                if (model.GetStandaloneModel() is { } standalone)
                {
                    string method = emitter.EmitObject(
                        model: standalone, target: contract.TargetType, fallback: false, sharedFactory: factory
                    );
                    wrappers.Add(item: new { Access = "protected override", Name = "Standalone", Method = method });
                }

                break;
            case JsonDiscriminatorModel model:
                emitter.EmitVariants(
                    variants: model.Variants, target: contract.TargetType, property: model.PropertyName,
                    discriminator: null, readOnly: false, contract: contract);
                break;
        }

        return TemplateRenderer.Render(name: "JsonConverter.scriban", model: new
        {
            source.Imports,
            source.NamespaceName,
            source.ClassName,
            Target = contract.TargetType,
            Open = contract.Definition is JsonDiscriminatorModel { AllowsExtensions: true },
            ExternalParent = externalParent,
            Parents = parents,
            Wrappers = wrappers,
            FieldTypes = emitter._fieldTypes,
            Methods = String.Join(separator: "\n\n",
                values: emitter._methods.Select(selector: static method => method.TrimEnd())),
        });
    }

    internal static string RenderFields(
        string name,
        JsonObjectModel model
    ) => TemplateRenderer.Render(name: "JsonFields.scriban", model: new
    {
        Name = name,
        Fields = model.Fields.Where(predicate: static field => field.Argument is not null)
            .Select(selector: static field => new
            {
                Property = Identifier(name: field.PropertyName),
                field.Argument!.Type,
                Required = field is not JsonOptionalFieldModel,
            }),
    });

    private static object DescribeParent(JsonParentModel parent)
    {
        string value = Literal(value: parent.Value);
        if (parent.IsExternal)
            return new { External = true, Type = parent.Contract.TargetType, Value = value };

        JsonDiscriminatorModel discriminator = (JsonDiscriminatorModel)parent.Contract.Definition;
        return new
        {
            External = false,
            Type = parent.Contract.ContractType,
            Value = value,
            Name = GetPropertyNameExpression(property: discriminator.PropertyName, jsonName: null),
            Comparison = GetComparison(ignoreCase: discriminator.Variants.IgnoreCase),
        };
    }

    private string EmitObject(JsonObjectModel model, string target, bool fallback, string? sharedFactory = null)
    {
        string id = NextMethodId(access: out string access);
        object[] fields = model.Fields.Select(selector: field => Field(field: field, readOnly: fallback)).ToArray();
        string? fieldsType = null;
        if (model.Factory.Kind == JsonCreationKind.TypedFields)
        {
            fieldsType = JsonFactoryModel.FieldsName;
            if (fallback)
                fieldsType = JsonFactoryModel.UnknownFieldsName;
            if (sharedFactory is null)
                _fieldTypes.Add(item: RenderFields(name: fieldsType, model: model));
        }

        _methods.Add(item: TemplateRenderer.Render(name: "JsonObject.scriban", model: new
        {
            Id = id,
            SharedFactory = sharedFactory,
            FieldsType = fieldsType,
            Initializer = model.Factory.Kind == JsonCreationKind.Initializer,
            SelfFactory = model.Factory.Kind == JsonCreationKind.SelfFactory,
            Named = model.Factory.Kind is JsonCreationKind.Parameters or JsonCreationKind.SelfFactory,
            HasFactory = model.Factory.Expression is not null,
            Access = access,
            Target = target,
            Fields = fields,
            UnknownHandler = model.Factory.Kind == JsonCreationKind.UnknownHandler,
            FirstFlatten = model.Fields.OfType<JsonFlattenFieldModel>().FirstOrDefault()?.Argument.Index,
            Fallback = fallback,
            model.Factory.Expression,
            model.Factory.DelegateType,
            HasNames = model.Fields.Any(predicate: static field => field is not JsonFlattenFieldModel),
            HasProperties = model.Fields.Any(predicate: static field =>
                field is JsonRequiredFieldModel or JsonOptionalFieldModel),
        }));
        return id;
    }

    private string EmitVariants(
        JsonVariantsModel variants,
        string target,
        string? property,
        string? discriminator,
        bool readOnly,
        JsonContractModel? contract = null)
    {
        string id = NextMethodId(access: out string access);
        string? fallback = null;
        if (variants.OnUnknown is { } unknown)
            fallback = EmitObject(model: unknown, target: target, fallback: true);

        IEnumerable<JsonVariantModel> cases = variants.Cases;
        if (contract is not null)
            cases = contracts.GetCases(contract: contract);

        var readCases = cases.Select(selector: variant => new
        {
            Value = Literal(value: variant.Value),
            Type = variant.TargetType,
            variant.InheritanceDepth,
            Methods = ResolveMethods(
                targetType: variant.TargetType,
                targetKey: variant.TargetKey,
                selected: property is not null
            ),
        }).ToArray();

        // У Flatten с внешним ключом первая успешная проверка типа определяет весь записываемый вариант.
        var writeCases = readCases;
        if (property is null && !readOnly)
            writeCases = readCases.OrderByDescending(keySelector: static item => item.InheritanceDepth).ToArray();

        _methods.Add(item: TemplateRenderer.Render(name: "JsonVariants.scriban", model: new
        {
            Id = id,
            Access = access,
            Target = target,
            Name = GetPropertyNameExpression(property: property, jsonName: discriminator),
            Key = Literal(value: property ?? discriminator!),
            Property = Identifier(name: property),
            ReadOnly = readOnly,
            Open = contract?.Definition is JsonDiscriminatorModel { AllowsExtensions: true },
            HasParents = isVariant,
            Fallback = fallback,
            Comparison = GetComparison(ignoreCase: variants.IgnoreCase),
            Cases = readCases,
            WriteCases = writeCases,
            Fields = variants.WriteFields.Select(selector: field => Field(field: field, readOnly: false)).ToArray(),
        }));
        return id;
    }

    private object Field(JsonFieldModel field, bool readOnly)
    {
        object? nested = null;
        if (field is JsonFlattenFieldModel flat)
        {
            if (flat.Variants is { } variants)
            {
                string id = EmitVariants(
                    variants: variants,
                    target: flat.Argument.Type,
                    property: null,
                    discriminator: flat.Discriminator,
                    readOnly: readOnly
                );
                nested = new { Read = $"Read{id}", Write = $"Write{id}", Describe = $"Describe{id}" };
            }
            else
                nested = ResolveMethods(targetType: flat.Argument.Type, targetKey: flat.TargetKey);
        }

        return new
        {
            Property = Identifier(name: field.PropertyName),
            Receiver = field.ReceiverType,
            Key = Literal(value: field.PropertyName),
            Name = GetPropertyNameExpression(property: field.PropertyName, jsonName: field.JsonName),
            Required = field is JsonRequiredFieldModel,
            Optional = field is JsonOptionalFieldModel,
            Derived = (field as JsonOptionalFieldModel)?.DerivedType,
            CollectionItem = (field as JsonOptionalFieldModel)?.CollectionItemType,
            field.WriteType,
            Index = field.Argument?.Index,
            Type = field.Argument?.Type,
            Nested = nested,
        };
    }

    private string NextMethodId(out string access)
    {
        int id = _nextId++;
        if (id == 0)
        {
            access = "internal";
            if (isVariant)
                return "Variant";

            return "Content";
        }

        access = "private";
        return id.ToString(provider: CultureInfo.InvariantCulture);
    }

    private static string GetComparison(bool ignoreCase)
    {
        if (ignoreCase)
            return "OrdinalIgnoreCase";

        return "Ordinal";
    }

    private object ResolveMethods(string targetType, string targetKey, bool selected = false)
    {
        if (contracts.FindContract(targetKey: targetKey) is { ContractType: var contract })
        {
            string method = "Content";
            if (selected)
                method = "Variant";

            return new
            {
                Read = $"{contract}.Converter.Read{method}",
                Write = $"{contract}.Converter.Write{method}",
                Describe = $"{contract}.Converter.Describe{method}",
            };
        }

        string suffix = "Nested";
        if (selected)
            suffix = "NestedVariant";

        return new
        {
            Read = $"Read{suffix}<{targetType}>",
            Write = $"Write{suffix}<{targetType}>",
            Describe = $"Describe{suffix}<{targetType}>",
        };
    }

    private static string GetPropertyNameExpression(string? property, string? jsonName)
    {
        if (jsonName is not null)
            return Literal(value: jsonName);

        return $"GetPropertyName(options: options, property: {Literal(value: property!)})";
    }

    private static string? Identifier(string? name)
    {
        if (name is null || SyntaxFacts.GetKeywordKind(text: name) == SyntaxKind.None)
            return name;

        return "@" + name;
    }

    private static string Literal(string value)
        => SymbolDisplay.FormatLiteral(value: value, quote: true);
}
