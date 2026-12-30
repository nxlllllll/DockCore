using Microsoft.CodeAnalysis;

namespace DockCore.Validation.Generator;

internal sealed class ValidationMapping(IMethodSymbol method, INamedTypeSymbol validator, Compilation compilation)
{
    internal string Owner { get; } = method.ContainingType.ToDisplayString(
        format: SymbolDisplayFormat.FullyQualifiedFormat);
    internal string Method { get; } = method.Name;
    internal string Request { get; } = method.Parameters[0].Type.ToDisplayString(
        format: SymbolDisplayFormat.FullyQualifiedFormat);
    internal string Validator { get; } = validator.ToDisplayString(format: SymbolDisplayFormat.FullyQualifiedFormat);
    internal string ReturnType { get; } = method.ReturnType.ToDisplayString(
        format: SymbolDisplayFormat.FullyQualifiedFormat);
    internal string? FailureExpression { get; } = GetFailureExpression(
        type: method.ReturnType, compilation: compilation);

    private static string? GetFailureExpression(ITypeSymbol type, Compilation compilation)
    {
        if (type is not INamedTypeSymbol result)
            return null;

        if (IsType(type: result, compilation: compilation, name: "System.Threading.Tasks.Task`1") ||
            IsType(type: result, compilation: compilation, name: "System.Threading.Tasks.ValueTask`1"))
        {
            if (result.TypeArguments[0] is not INamedTypeSymbol inner)
                return null;

            result = inner;
        }

        if (!result.IsUnion || !AcceptsOperationError(result: result, compilation: compilation))
            return null;

        string target = result.ToDisplayString(format: SymbolDisplayFormat.FullyQualifiedFormat);
        return $"({target})error";
    }

    private static bool AcceptsOperationError(INamedTypeSymbol result, Compilation compilation)
    {
        const string Marker = "DockCore.Sdk.Results.IResult";
        const string Error = "DockCore.Shared.Errors.OperationError";
        var marker = compilation.GetTypeByMetadataName(fullyQualifiedMetadataName: Marker);
        var error = compilation.GetTypeByMetadataName(fullyQualifiedMetadataName: Error);
        return result.AllInterfaces.Contains(value: marker, comparer: SymbolEqualityComparer.Default) &&
            result.UnionCaseTypes.Contains(value: error, comparer: SymbolEqualityComparer.Default);
    }

    private static bool IsType(INamedTypeSymbol type, Compilation compilation, string name)
        => SymbolEqualityComparer.Default.Equals(
            x: type.OriginalDefinition,
            y: compilation.GetTypeByMetadataName(fullyQualifiedMetadataName: name)
        );
}
