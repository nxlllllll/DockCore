using DockCore.Json.Generator.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace DockCore.Json.Generator.Analysis;

/// <summary>Проверяет доступность фабрики или инициализатора до генерации конвертера.</summary>
internal static class JsonCreationAnalyzer
{
    internal static Diagnostic? Validate(
        Compilation compilation,
        ITypeSymbol target,
        IEnumerable<JsonFieldModel> fields,
        IArgumentOperation mode,
        JsonParameterAnalyzer parameters,
        out JsonCreationKind kind)
    {
        kind = JsonCreationKind.Initializer;
        if (mode.Value.ConstantValue is not { HasValue: true, Value: int choice and (0 or 1) })
            return Invalid(mode: mode, target: target, reason: "select Initializer or SelfFactory explicitly");

        if (choice == 1)
        {
            kind = JsonCreationKind.SelfFactory;
            INamedTypeSymbol? factory = compilation.GetTypeByMetadataName(fullyQualifiedMetadataName: "DockCore.Sdk.Creation.ISelfCreator`1");
            INamedTypeSymbol? creator = factory?.Construct(typeArguments: [target]);
            if (creator is null || !target.AllInterfaces.Contains(value: creator, comparer: SymbolEqualityComparer.Default))
                return Invalid(mode: mode, target: target, reason: "implement ISelfCreator for this model");

            ISymbol create = creator.GetMembers(name: "Create").Single();
            if (target.FindImplementationForInterfaceMember(interfaceMember: create) is IMethodSymbol method)
                parameters.Analyze(method: method, fields: fields);

            return null;
        }

        if (target is not INamedTypeSymbol model || model.IsAbstract || model.TypeKind == TypeKind.Interface)
            return Invalid(mode: mode, target: target, reason: "an initializer requires a concrete model");

        IMethodSymbol? constructor = model.InstanceConstructors.FirstOrDefault(
            predicate: ctor => ctor.Parameters.IsEmpty && compilation.IsSymbolAccessibleWithin(symbol: ctor, within: compilation.Assembly)
        );
        if (constructor is null)
            return Invalid(mode: mode, target: target, reason: "no accessible parameterless constructor");

        HashSet<string> assigned = new HashSet<string>(comparer: StringComparer.Ordinal);
        foreach (JsonFieldModel field in fields)
        {
            if (field is JsonWriteFieldModel)
                continue;

            string name = field.PropertyName;
            IPropertySymbol? property = FindProperty(model: model, name: name);
            if (property?.SetMethod is not { } setter || !compilation.IsSymbolAccessibleWithin(symbol: setter, within: compilation.Assembly))
                return Invalid(mode: mode, target: target, reason: $"'{name}' has no accessible setter");

            if (field.Argument is { } argument && !CanInitialize(property: property, argument: argument))
                return Invalid(mode: mode, target: target, reason: $"cannot assign '{argument.Type}' to '{name}'");

            assigned.Add(item: name);
        }

        if (constructor.GetAttributes().Any(predicate: static attribute => attribute.AttributeClass?.ToDisplayString() is "System.Diagnostics.CodeAnalysis.SetsRequiredMembersAttribute"))
            return null;

        for (INamedTypeSymbol? type = model; type is not null; type = type.BaseType)
        {
            foreach (ISymbol member in type.GetMembers())
            {
                if (member is IPropertySymbol { IsRequired: true } or IFieldSymbol { IsRequired: true } && !assigned.Contains(item: member.Name))
                    return Invalid(mode: mode, target: target, reason: $"missing required member '{member.Name}'");
            }
        }

        return null;
    }

    private static bool CanInitialize(IPropertySymbol property, JsonArgumentModel argument)
    {
        if (property.NullableAnnotation == NullableAnnotation.NotAnnotated && argument.Type.EndsWith(value: "?", comparisonType: StringComparison.Ordinal))
            return false;

        return String.Equals(
            a: property.Type.GetContractKey(),
            b: argument.RuntimeType,
            comparisonType: StringComparison.Ordinal
        );
    }

    private static IPropertySymbol? FindProperty(INamedTypeSymbol model, string name)
    {
        for (INamedTypeSymbol? type = model; type is not null; type = type.BaseType)
        {
            if (type.GetMembers(name: name).OfType<IPropertySymbol>().FirstOrDefault() is { } property)
                return property;
        }

        return null;
    }

    private static Diagnostic Invalid(
        IArgumentOperation mode,
        ITypeSymbol target,
        string reason
    ) => Diagnostic.Create(
        descriptor: JsonDiagnostics.InvalidCreation,
        location: mode.Syntax.GetLocation(),
        messageArgs: [target, reason]
    );
}
