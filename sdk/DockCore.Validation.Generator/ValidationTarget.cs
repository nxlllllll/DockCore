using Microsoft.CodeAnalysis;

namespace DockCore.Validation.Generator;

internal sealed class ValidationTarget(IMethodSymbol method, ITypeSymbol? validator)
{
    internal IMethodSymbol Method { get; } = method;
    internal ITypeSymbol? Validator { get; } = validator;
}
