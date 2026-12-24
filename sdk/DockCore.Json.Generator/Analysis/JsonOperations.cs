using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace DockCore.Json.Generator.Analysis;

internal static class JsonOperations
{
    private static readonly SymbolDisplayFormat TypeFormat = SymbolDisplayFormat.FullyQualifiedFormat.WithMiscellaneousOptions(options:
        SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions |
        SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier
    );

    internal static string TypeName(this ITypeSymbol type)
        => type.ToDisplayString(format: TypeFormat);

    // Ссылочные аннотации влияют на сигнатуру C#, но не различают типы контрактов.
    internal static string GetContractKey(this ITypeSymbol type)
        => type.ToDisplayString(format: SymbolDisplayFormat.FullyQualifiedFormat);

    internal static IMethodBodyOperation? GetBody(
        this IMethodSymbol method,
        Compilation compilation,
        CancellationToken cancellationToken)
    {
        SyntaxNode? declaration = method.DeclaringSyntaxReferences.FirstOrDefault()
            ?.GetSyntax(cancellationToken: cancellationToken);
        if (declaration is null || !compilation.ContainsSyntaxTree(syntaxTree: declaration.SyntaxTree))
            return null;

        return compilation.GetSemanticModel(syntaxTree: declaration.SyntaxTree).GetOperation(
            node: declaration,
            cancellationToken: cancellationToken
        ) as IMethodBodyOperation;
    }

    // Roslyn оборачивает тело выражения в неявные блок и return.
    internal static IOperation? ReturnedValue(this IBlockOperation body)
    {
        if (body.Operations.Length != 1 || body.Operations[0] is not IReturnOperation result)
            return null;

        IOperation? value = result.ReturnedValue;
        while (value is IConversionOperation { IsImplicit: true, OperatorMethod: null } conversion)
            value = conversion.Operand;

        return value;
    }

    internal static IArgumentOperation Argument(
        this IInvocationOperation call,
        string name
    ) => call.Arguments.First(predicate: arg => String.Equals(
        a: arg.Parameter?.Name,
        b: name,
        comparisonType: StringComparison.Ordinal
    ));

    // Восстанавливаем порядок вызовов и отвергаем цепочки от чужого параметра или метода.
    internal static Stack<IInvocationOperation>? Chain(
        this IOperation? expression,
        IParameterSymbol parameter)
    {
        Stack<IInvocationOperation> calls = new Stack<IInvocationOperation>();
        while (expression is IInvocationOperation call)
        {
            if (call.TargetMethod.IsStatic || !BelongsToBuilder(method: call.TargetMethod, parameter: parameter))
                return null;

            calls.Push(item: call);
            expression = call.Instance;
        }

        if (expression is IParameterReferenceOperation root &&
            SymbolEqualityComparer.Default.Equals(x: root.Parameter, y: parameter))
            return calls;

        return null;
    }

    private static bool BelongsToBuilder(IMethodSymbol method, IParameterSymbol parameter)
    {
        for (INamedTypeSymbol? owner = parameter.Type.ContainingType; owner is not null; owner = owner.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(x: method.ContainingType.ContainingType, y: owner))
                return true;
        }

        return false;
    }
}
