using System.Collections.Immutable;
using DockCore.Json.Generator.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace DockCore.Json.Generator.Analysis;

internal static class JsonFieldAnalyzer
{
    internal static Diagnostic? AddField(
        IInvocationOperation call,
        ImmutableArray<JsonFieldModel>.Builder fields,
        int index = 0)
    {
        IOperation selector = call.Argument(name: "property").Value;
        IPropertySymbol? property = GetProperty(selector: selector);
        if (property is null)
        {
            return Diagnostic.Create(
                descriptor: JsonDiagnostics.InvalidSelector,
                location: selector.Syntax.GetLocation());
        }

        string? jsonName = null;
        bool ignoreEmpty = false;
        foreach (IArgumentOperation option in call.Arguments)
        {
            string? name = option.Parameter?.Name;
            if (name is "property")
                continue;

            if (!option.Value.ConstantValue.HasValue)
            {
                return Diagnostic.Create(
                    descriptor: JsonDiagnostics.NonConstantOption,
                    location: option.Value.Syntax.GetLocation(),
                    messageArgs: [name]);
            }

            if (name is "name")
                jsonName = (string?)option.Value.ConstantValue.Value;
            if (name is "ignoreEmpty")
                ignoreEmpty = option.Value.ConstantValue.Value is true;
        }

        fields.Add(item: CreateField(
            call: call,
            property: property,
            jsonName: jsonName,
            ignoreEmpty: ignoreEmpty,
            index: index
        ));
        return null;
    }

    internal static IPropertySymbol? GetProperty(IOperation selector)
    {
        if (selector is not IDelegateCreationOperation { Target: IAnonymousFunctionOperation lambda } ||
            lambda.Body.ReturnedValue() is not IPropertyReferenceOperation
            {
                Instance: IParameterReferenceOperation receiver,
                Property.IsIndexer: false,
            } reference ||
            !SymbolEqualityComparer.Default.Equals(x: receiver.Parameter, y: lambda.Symbol.Parameters[0]))
            return null;

        return reference.Property;
    }

    private static JsonFieldModel CreateField(
        IInvocationOperation call,
        IPropertySymbol property,
        string? jsonName,
        bool ignoreEmpty,
        int index)
    {
        IMethodSymbol method = call.TargetMethod;
        // Селектор может приводить свойство к базовому типу. У Optional<TDerived, TProperty> нужен TProperty.
        ITypeSymbol selectedType = method.TypeArguments.Last();
        string propertyType = property.Type.TypeName();
        if (method.Name is "Write")
        {
            return new JsonWriteFieldModel(
                propertyName: property.Name,
                propertyType: propertyType,
                jsonName: jsonName,
                writeType: selectedType.TypeName());
        }

        string readType = selectedType.TypeName();
        string runtimeType = selectedType.GetContractKey();
        if (method.Name is "Optional" && !readType.EndsWith(value: "?", comparisonType: StringComparison.Ordinal))
        {
            readType += "?";
            if (selectedType.IsValueType)
                runtimeType += "?";
        }

        JsonArgumentModel argument = new JsonArgumentModel(index: index, type: readType, runtimeType: runtimeType);

        if (method.Name is "Required")
        {
            return new JsonRequiredFieldModel(
                propertyName: property.Name,
                propertyType: propertyType,
                jsonName: jsonName,
                argument: argument);
        }

        string? derivedType = null;
        if (method.Arity == 2)
            derivedType = method.TypeArguments[0].TypeName();

        string? itemType = null;
        if (ignoreEmpty)
        {
            INamedTypeSymbol? sequence = selectedType.AllInterfaces.FirstOrDefault(
                predicate: static type => type.OriginalDefinition.SpecialType is SpecialType.System_Collections_Generic_IEnumerable_T
            );
            if (selectedType.OriginalDefinition.SpecialType is SpecialType.System_Collections_Generic_IEnumerable_T)
                sequence = (INamedTypeSymbol)selectedType;

            itemType = sequence?.TypeArguments[0].TypeName() ?? "object?";
        }

        // Для int? ноль отличается от default. Сохраняем nullable-обёртку при записи.
        string writeType = selectedType.TypeName();
        if (property.Type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
            writeType = readType;

        return new JsonOptionalFieldModel(
            propertyName: property.Name,
            propertyType: propertyType,
            jsonName: jsonName,
            writeType: writeType,
            argument: argument,
            derivedType: derivedType,
            collectionItemType: itemType);
    }
}
