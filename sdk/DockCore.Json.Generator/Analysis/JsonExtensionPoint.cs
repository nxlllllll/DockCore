using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace DockCore.Json.Generator.Analysis;

/// <summary>Правила сравнения и занятые ключи открытого контракта.</summary>
internal sealed class JsonExtensionPoint(
    string owner,
    bool ignoreCase,
    IEnumerable<string> values,
    IEnumerable<string> types)
{
    internal string Owner { get; } = owner;
    internal bool IgnoreCase { get; } = ignoreCase;
    internal IEnumerable<string> Values { get; } = values;
    internal IEnumerable<string> Types { get; } = types;

    internal static IEnumerable<JsonExtensionPoint> FindExternal(
        Compilation compilation,
        ITypeSymbol target,
        CancellationToken cancellationToken)
    {
        if (SymbolEqualityComparer.Default.Equals(x: target.ContainingAssembly, y: compilation.Assembly))
            yield break;

        // Контракт может быть объявлен отдельно от модели. Читаем только метаданные ссылок.
        foreach (IAssemblySymbol assembly in compilation.SourceModule.ReferencedAssemblySymbols)
        {
            cancellationToken.ThrowIfCancellationRequested();
            INamedTypeSymbol? marker = assembly.GetTypeByMetadataName(
                fullyQualifiedMetadataName: "DockCore.Generated.JsonOpenContractAttribute"
            );
            if (marker is null)
                continue;

            foreach (AttributeData attribute in assembly.GetAttributes())
            {
                ImmutableArray<TypedConstant> arguments = attribute.ConstructorArguments;
                if (!SymbolEqualityComparer.Default.Equals(x: attribute.AttributeClass, y: marker) ||
                    arguments.Length != 4 ||
                    arguments[0] is not { Kind: TypedConstantKind.Type, Value: ITypeSymbol model } ||
                    arguments[1] is not { Kind: TypedConstantKind.Primitive, Value: bool ignoreCase } ||
                    arguments[2] is not { Kind: TypedConstantKind.Array, IsNull: false } values ||
                    arguments[3] is not { Kind: TypedConstantKind.Array, IsNull: false } types ||
                    !SymbolEqualityComparer.Default.Equals(x: model, y: target))
                    continue;

                yield return new JsonExtensionPoint(
                    owner: assembly.Name,
                    ignoreCase: ignoreCase,
                    values: values.Values.Select(selector: static value => value.Value).OfType<string>().ToArray(),
                    types: types.Values.Select(selector: static type => type.Value).OfType<ITypeSymbol>()
                        .Select(selector: static type => type.GetContractKey()).ToArray()
                );
            }
        }
    }
}
