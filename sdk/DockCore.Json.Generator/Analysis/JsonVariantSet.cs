using System.Collections.Immutable;
using DockCore.Json.Generator.Models;
using Microsoft.CodeAnalysis;

namespace DockCore.Json.Generator.Analysis;

/// <summary>Проверяет однозначность выбора варианта при чтении и записи.</summary>
internal sealed class JsonVariantSet(
    ITypeSymbol target,
    StringComparer comparer,
    Compilation compilation,
    CancellationToken cancellationToken)
{
    private readonly HashSet<string> _values = new HashSet<string>(comparer: comparer);
    private readonly HashSet<ITypeSymbol> _types = new HashSet<ITypeSymbol>(comparer: SymbolEqualityComparer.Default);
    private readonly List<JsonVariantModel> _variants = new List<JsonVariantModel>();

    internal ImmutableArray<JsonVariantModel> Build() => _variants.ToImmutableArray();

    internal bool Add(ITypeSymbol type, string? value)
    {
        if (String.IsNullOrWhiteSpace(value: value) || type.IsAbstract ||
            SymbolEqualityComparer.Default.Equals(x: target, y: type) ||
            !_values.Add(item: value!) || !_types.Add(item: type))
            return false;

        _variants.Add(item: new JsonVariantModel(
            value: value!,
            targetType: type.TypeName(),
            targetKey: type.GetContractKey(),
            inheritanceDepth: GetInheritanceDepth(type: type)
        ));
        return true;
    }

    internal bool AddFromAttribute(ITypeSymbol attribute, IAssemblySymbol? assembly)
    {
        if (assembly is null)
            return false;

        int before = _variants.Count;
        foreach (INamedTypeSymbol type in Types(container: assembly.GlobalNamespace))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (type.IsAbstract || type.IsGenericType)
                continue;

            foreach (AttributeData data in type.GetAttributes())
            {
                if (!SymbolEqualityComparer.Default.Equals(x: data.AttributeClass, y: attribute) ||
                    !compilation.IsSymbolAccessibleWithin(symbol: type, within: compilation.Assembly) ||
                    compilation.ClassifyCommonConversion(source: type, destination: target)
                        is not { IsImplicit: true, IsReference: true })
                    continue;

                if (data.ConstructorArguments.Length != 1 ||
                    !Add(type: type, value: data.ConstructorArguments[0].Value as string))
                    return false;
            }
        }

        return _variants.Count > before;
    }

    private static int GetInheritanceDepth(ITypeSymbol type)
    {
        int depth = 0;
        for (INamedTypeSymbol? parent = type.BaseType; parent is not null; parent = parent.BaseType)
            depth++;

        return depth;
    }

    private static IEnumerable<INamedTypeSymbol> Types(INamespaceOrTypeSymbol container)
    {
        foreach (INamespaceOrTypeSymbol member in container.GetMembers().OfType<INamespaceOrTypeSymbol>())
        {
            if (member is INamedTypeSymbol type)
                yield return type;

            foreach (INamedTypeSymbol nested in Types(container: member))
                yield return nested;
        }
    }
}
