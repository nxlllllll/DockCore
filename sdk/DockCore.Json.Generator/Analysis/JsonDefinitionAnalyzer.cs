using System.Collections.Immutable;
using DockCore.Json.Generator.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace DockCore.Json.Generator.Analysis;

/// <summary>Разбирает одно определение, включая вложенные варианты и фабрику неизвестного значения.</summary>
internal sealed class JsonDefinitionAnalyzer(
    Compilation compilation,
    CancellationToken cancellationToken,
    SyntaxTree? fieldsTree = null)
{
    private readonly HashSet<string> _fieldTypes = new HashSet<string>(comparer: StringComparer.Ordinal);

    internal JsonParameterAnalyzer Parameters { get; } = new JsonParameterAnalyzer(
        compilation: compilation,
        cancellationToken: cancellationToken
    );

    internal Diagnostic? Error { get; private set; }

    internal JsonDefinitionModel? Analyze(IOperation? expression, IParameterSymbol parameter, bool isExtension = false)
    {
        if (expression.Chain(parameter: parameter) is not { Count: > 0 } calls)
            return null;

        ITypeSymbol target = parameter.Type.ContainingType.TypeArguments[0];
        if (isExtension)
        {
            JsonVariantsModel? extra = ReadVariants(
                calls: calls, target: target, variantAssembly: compilation.Assembly
            );
            if (extra is null)
                return null;

            return new JsonExtensionModel(
                cases: extra.Cases,
                // Двух объявлений достаточно для диагностики неоднозначности.
                externalParents: JsonExtensionPoint.FindExternal(
                    compilation: compilation, target: target, cancellationToken: cancellationToken
                ).Take(count: 2).ToImmutableArray()
            );
        }

        if (calls.Peek().TargetMethod.Name is not "Discriminator")
            return ReadObject(calls: calls, target: target);

        IInvocationOperation discriminator = calls.Pop();
        IPropertySymbol? property = Property(call: discriminator);
        if (property is null)
            return null;

        JsonVariantsModel? variants = ReadVariants(
            calls: calls,
            target: target,
            variantAssembly: target.ContainingAssembly,
            allowOpenContract: true
        );
        if (variants is null)
            return null;

        return new JsonDiscriminatorModel(
            propertyName: property.Name,
            variants: variants,
            allowsExtensions: calls.Any(predicate: static call => call.TargetMethod.Name is "AllowExtensions")
        );
    }

    private JsonDefinitionModel? ReadObject(
        Stack<IInvocationOperation> calls,
        ITypeSymbol target)
    {
        ImmutableArray<JsonFieldModel>.Builder fields = ImmutableArray.CreateBuilder<JsonFieldModel>();
        JsonFieldComposer composer = new JsonFieldComposer(
            compilation: compilation,
            cancellationToken: cancellationToken
        );
        Error = composer.Expand(calls: calls, target: target);
        if (Error is not null)
            return null;

        int index = 0;
        foreach (IInvocationOperation call in composer.Calls)
        {
            switch (call.TargetMethod.Name)
            {
                case "Build":
                    return new JsonFragmentModel();
                case "Create":
                    IArgumentOperation argument = call.Arguments[0];
                    if (argument.Parameter?.Name is "mode")
                    {
                        Error = JsonCreationAnalyzer.Validate(
                            compilation: compilation,
                            target: target,
                            fields: fields,
                            mode: argument,
                            parameters: Parameters,
                            kind: out JsonCreationKind kind
                        );
                        if (Error is not null)
                            return null;

                        return new JsonObjectModel(
                            fields: fields.ToImmutable(), factory: new JsonFactoryModel(kind: kind));
                    }

                    bool typed = call.TargetMethod.IsGenericMethod;
                    if (typed && !ValidateFieldsType(call: call, fields: fields))
                        return null;

                    return CreateObject(fields: fields.ToImmutable(), argument: argument, typed: typed);
                case "Flatten":
                    JsonFlattenFieldModel? flatten = ReadFlatten(call: call, index: index++);
                    if (flatten is null)
                        return null;

                    fields.Add(item: flatten);
                    break;
                case "Required" or "Optional" or "Write":
                    Error = JsonFieldAnalyzer.AddField(call: call, fields: fields, index: index);
                    if (call.TargetMethod.Name is not "Write")
                        index++;

                    if (Error is not null)
                        return null;

                    break;
                default:
                    return null;
            }

            Error = composer.CheckField(call: call, field: fields[fields.Count - 1], target: target);
            if (Error is not null)
                return null;
        }

        return null;
    }

    private JsonFlattenFieldModel? ReadFlatten(IInvocationOperation call, int index)
    {
        IPropertySymbol? property = Property(call: call);
        if (property is null)
            return null;

        IMethodSymbol method = call.TargetMethod;
        ITypeSymbol target = method.TypeArguments[0];
        string? discriminator = null;
        JsonVariantsModel? variants = null;
        bool onlyWhenNested = false;
        if (call.Arguments.Length == 2)
        {
            IOperation option = call.Argument(name: "onlyWhenNested").Value;
            if (option.ConstantValue is not { HasValue: true, Value: bool enabled })
            {
                Error = Diagnostic.Create(
                    descriptor: JsonDiagnostics.NonConstantOption,
                    location: option.Syntax.GetLocation(),
                    messageArgs: ["onlyWhenNested"]
                );
                return null;
            }

            onlyWhenNested = enabled;
        }
        else if (call.Arguments.Length == 3)
        {
            discriminator = Constant(call: call, name: "discriminator");
            if (discriminator is null ||
                call.Argument(name: "variants").Value is not IDelegateCreationOperation
                {
                    Target: IAnonymousFunctionOperation lambda,
                } ||
                lambda.Body.ReturnedValue().Chain(parameter: lambda.Symbol.Parameters[0]) is not { } calls)
                return null;

            variants = ReadVariants(calls: calls, target: target, variantAssembly: target.ContainingAssembly);
            if (variants is null)
                return null;
        }

        return new JsonFlattenFieldModel(
            propertyName: property.Name,
            propertyType: property.Type.TypeName(),
            argument: new JsonArgumentModel(
                index: index,
                type: target.TypeName(),
                runtimeType: target.GetContractKey()
            ),
            targetKey: target.GetContractKey(),
            onlyWhenNested: onlyWhenNested,
            discriminator: discriminator,
            variants: variants);
    }

    private JsonVariantsModel? ReadVariants(
        Stack<IInvocationOperation> calls,
        ITypeSymbol target,
        IAssemblySymbol? variantAssembly,
        bool allowOpenContract = false)
    {
        bool ignoreCase = calls.Any(predicate: static call => call.TargetMethod.Name is "IgnoreCase");
        StringComparer comparer = StringComparer.Ordinal;
        if (ignoreCase)
            comparer = StringComparer.OrdinalIgnoreCase;

        JsonVariantSet variants = new JsonVariantSet(
            target: target, comparer: comparer, compilation: compilation, cancellationToken: cancellationToken);
        ImmutableArray<JsonFieldModel>.Builder fields = ImmutableArray.CreateBuilder<JsonFieldModel>();
        JsonObjectModel? fallback = null;
        foreach (IInvocationOperation call in calls)
        {
            IMethodSymbol method = call.TargetMethod;
            switch (method.Name)
            {
                case "On":
                    string? value = Constant(call: call, name: "value");
                    if (value is null)
                        return null;

                    if (!variants.Add(type: method.TypeArguments[0], value: value))
                        return InvalidVariant(call: call);

                    break;
                case "FromAttribute":
                    if (!variants.AddFromAttribute(attribute: method.TypeArguments[0], assembly: variantAssembly))
                        return InvalidVariant(call: call);

                    break;
                case "AllowExtensions":
                    if (!allowOpenContract)
                    {
                        Error = Diagnostic.Create(
                            descriptor: JsonDiagnostics.InvalidOpenness, location: call.Syntax.GetLocation()
                        );
                        return null;
                    }

                    allowOpenContract = false;
                    break;
                case "IgnoreCase":
                    break;
                case "Write":
                    Error = JsonFieldAnalyzer.AddField(call: call, fields: fields);
                    if (Error is not null)
                        return null;

                    break;
                case "OnUnknown":
                    fallback = ReadUnknown(argument: call.Arguments[0]);
                    if (fallback is null)
                        return null;

                    break;
                default:
                    return null;
            }
        }

        return new JsonVariantsModel(
            cases: variants.Build(), ignoreCase: ignoreCase, writeFields: fields.ToImmutable(), onUnknown: fallback);
    }

    private JsonObjectModel? ReadUnknown(IArgumentOperation argument)
    {
        if (argument.Parameter?.Name is "handler")
            return CreateObject(fields: [], argument: argument);

        if (argument.Value is not IDelegateCreationOperation { Target: IAnonymousFunctionOperation lambda })
            return null;

        return Analyze(expression: lambda.Body.ReturnedValue(), parameter: lambda.Symbol.Parameters[0])
            as JsonObjectModel;
    }

    private IPropertySymbol? Property(IInvocationOperation call)
    {
        IOperation selector = call.Argument(name: "property").Value;
        IPropertySymbol? property = JsonFieldAnalyzer.GetProperty(selector: selector);
        if (property is null)
        {
            Error = Diagnostic.Create(
                descriptor: JsonDiagnostics.InvalidSelector, location: selector.Syntax.GetLocation());
        }

        return property;
    }

    private string? Constant(IInvocationOperation call, string name)
    {
        IOperation argument = call.Argument(name: name).Value;
        if (!argument.ConstantValue.HasValue)
        {
            Error = Diagnostic.Create(
                descriptor: JsonDiagnostics.NonConstantOption,
                location: argument.Syntax.GetLocation(),
                messageArgs: [name]);
            return null;
        }

        if (argument.ConstantValue.Value is string value && !String.IsNullOrWhiteSpace(value: value))
            return value;

        Error = Diagnostic.Create(descriptor: JsonDiagnostics.InvalidVariant, location: argument.Syntax.GetLocation());
        return null;
    }

    private JsonVariantsModel? InvalidVariant(IInvocationOperation call)
    {
        Error ??= Diagnostic.Create(descriptor: JsonDiagnostics.InvalidVariant, location: call.Syntax.GetLocation());
        return null;
    }

    private bool ValidateFieldsType(IInvocationOperation call, IEnumerable<JsonFieldModel> fields)
    {
        string expected = JsonFactoryModel.FieldsName;
        if (call.Arguments[0].Parameter?.Type is INamedTypeSymbol { DelegateInvokeMethod.Parameters.Length: 2 })
            expected = JsonFactoryModel.UnknownFieldsName;

        bool validName = JsonFieldsBinder.IsGeneratedType(call: call, expected: expected, fieldsTree: fieldsTree);
        bool hasConflict = fields.Any(predicate: field => field.Argument is not null &&
            String.Equals(a: field.PropertyName, b: expected, comparisonType: StringComparison.Ordinal));
        if (validName && !hasConflict && _fieldTypes.Add(item: expected))
            return true;

        Error = Diagnostic.Create(
            descriptor: JsonDiagnostics.InvalidFields,
            location: call.Syntax.GetLocation(),
            messageArgs: [expected]);
        return false;
    }

    private JsonObjectModel? CreateObject(
        ImmutableArray<JsonFieldModel> fields,
        IArgumentOperation argument,
        bool typed = false)
    {
        string? method = null;
        switch (argument.Value)
        {
            case IDelegateCreationOperation { Target: IMethodReferenceOperation { Method.IsStatic: true } reference }:
                method = reference.Method.ToDisplayString();
                Parameters.Analyze(method: reference.Method, fields: fields);
                break;
            case IDelegateCreationOperation { Target: IAnonymousFunctionOperation lambda }
                when !CapturesContract(lambda: lambda):
                Parameters.Analyze(method: lambda.Symbol, fields: fields, body: lambda.Body);
                break;
            default:
                Error = Diagnostic.Create(
                    descriptor: JsonDiagnostics.InvalidFactory, location: argument.Value.Syntax.GetLocation());
                return null;
        }

        JsonCreationKind kind = JsonCreationKind.Parameters;
        if (typed)
            kind = JsonCreationKind.TypedFields;
        else if (argument.Parameter?.Name is "handler")
            kind = JsonCreationKind.UnknownHandler;
        else if (argument.Parameter?.Type is INamedTypeSymbol { DelegateInvokeMethod.Parameters.IsEmpty: true })
            kind = JsonCreationKind.Parameterless;

        JsonFactoryModel factory = new JsonFactoryModel(
            kind: kind,
            expression: argument.Value.Syntax.ToString(),
            delegateType: argument.Parameter?.Type?.TypeName(),
            method: method);
        return new JsonObjectModel(fields: fields, factory: factory);
    }

    private static bool CapturesContract(IAnonymousFunctionOperation lambda)
    {
        if (lambda.Symbol.IsStatic)
            return false;

        foreach (IOperation operation in lambda.Body.Descendants())
        {
            if (operation is IInstanceReferenceOperation
                { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance })
                return true;

            if (operation is IParameterReferenceOperation reference &&
                reference.Parameter.Locations.FirstOrDefault() is { } location &&
                !lambda.Syntax.Span.Contains(span: location.SourceSpan))
                return true;
        }

        return false;
    }
}
