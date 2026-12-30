using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace DockCore.Results.Analyzers;

internal sealed class ResultAnalysis(
    CSharpCompilation compilation,
    INamedTypeSymbol result,
    INamedTypeSymbol success,
    INamedTypeSymbol failure,
    INamedTypeSymbol flow,
    INamedTypeSymbol match)
{
    internal void CheckUnion(SyntaxNodeAnalysisContext context)
    {
        var declaration = (UnionDeclarationSyntax)context.Node;
        if (declaration.ParameterList is not { } list ||
            context.SemanticModel.GetDeclaredSymbol(
                declaration: declaration, cancellationToken: context.CancellationToken)
                is not INamedTypeSymbol union ||
            !IsAssignable(source: union, target: result))
            return;

        if (list.Parameters.Count != union.UnionCaseTypes.Length)
            return;

        for (int i = 0; i < union.UnionCaseTypes.Length; i++)
        {
            ITypeSymbol item = union.UnionCaseTypes[i];
            if (item.TypeKind is TypeKind.Error)
                continue;

            bool isSuccess = IsAssignable(source: item, target: success);
            bool isFailure = IsAssignable(source: item, target: failure);
            if (isSuccess != isFailure)
                continue;

            var descriptor = ResultDiagnostics.MissingMarker;
            if (isSuccess)
                descriptor = ResultDiagnostics.AmbiguousMarker;

            context.ReportDiagnostic(diagnostic: Diagnostic.Create(
                descriptor: descriptor, location: list.Parameters[i].GetLocation(), messageArgs: [item]));
        }
    }

    internal void CheckInvocation(OperationAnalysisContext context)
    {
        var call = (IInvocationOperation)context.Operation;
        IMethodSymbol method = call.TargetMethod;
        if (method.Name is not ("Success" or "Failure" or "Match") ||
            !SymbolEqualityComparer.Default.Equals(x: method.ContainingType.OriginalDefinition, y: flow) ||
            method.ContainingType.TypeArguments[0] is not INamedTypeSymbol { IsUnion: true } union ||
            IsOpen(type: union))
            return;

        if (method.Name is "Match")
        {
            CheckMatch(context: context, union: union, call: call);
            return;
        }

        ITypeSymbol handler = success;
        if (method.Name is "Failure")
            handler = failure;
        if (method.IsGenericMethod)
            handler = method.TypeArguments[0];

        if (!IsOpen(type: handler))
            CheckHandler(context: context, union: union, call: call, handler: handler, previous: null);
    }

    // Идём от Match по цепочке вызовов. За границей выражения набор обработчиков неизвестен.
    private void CheckMatch(OperationAnalysisContext context, INamedTypeSymbol union, IInvocationOperation call)
    {
        List<ITypeSymbol> previous = [];
        while (call.Parent is IInvocationOperation next && next.Instance == call &&
               SymbolEqualityComparer.Default.Equals(x: next.TargetMethod.ContainingType.OriginalDefinition, y: match))
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            IMethodSymbol method = next.TargetMethod;
            if (method.Name is "Resolve")
            {
                CheckCoverage(context: context, union: union, call: next, previous: previous);
                return;
            }

            if (method.Name is not ("Success" or "Failure"))
                return;

            ITypeSymbol handler = method.TypeArguments[0];
            if (IsOpen(type: handler))
                return;

            CheckHandler(context: context, union: union, call: next, handler: handler, previous: previous);
            previous.Add(item: handler);
            call = next;
        }
    }

    private void CheckHandler(
        OperationAnalysisContext context,
        INamedTypeSymbol union,
        IInvocationOperation call,
        ITypeSymbol handler,
        List<ITypeSymbol>? previous)
    {
        bool reachable = false;
        foreach (ITypeSymbol item in union.UnionCaseTypes)
        {
            if (!CanOverlap(item: item, handler: handler))
                continue;

            reachable = true;
            if (previous is null || !previous.Any(predicate: type =>
                IsAssignable(source: item, target: type) || IsAssignable(source: handler, target: type)))
                return;
        }

        if (reachable)
        {
            context.ReportDiagnostic(diagnostic: Diagnostic.Create(
                descriptor: ResultDiagnostics.Shadowed, location: LocationOf(call: call), messageArgs: [handler]));
            return;
        }

        context.ReportDiagnostic(diagnostic: Diagnostic.Create(
            descriptor: ResultDiagnostics.Unreachable,
            location: LocationOf(call: call), messageArgs: [union, handler]));
    }

    private void CheckCoverage(
        OperationAnalysisContext context,
        INamedTypeSymbol union,
        IInvocationOperation call,
        List<ITypeSymbol> previous)
    {
        var missing = union.UnionCaseTypes
            .Where(predicate: item => !previous.Any(predicate: type => IsAssignable(source: item, target: type)))
            .Select(selector: item => item.ToDisplayString(format: SymbolDisplayFormat.MinimallyQualifiedFormat));
        string names = String.Join(separator: ", ", values: missing);
        if (names.Length == 0)
            return;

        context.ReportDiagnostic(diagnostic: Diagnostic.Create(
            descriptor: ResultDiagnostics.Incomplete, location: LocationOf(call: call), messageArgs: [union, names]));
    }

    private bool CanOverlap(ITypeSymbol item, ITypeSymbol handler)
    {
        if (IsAssignable(source: item, target: handler) || IsAssignable(source: handler, target: item))
            return true;

        // Производный тип может реализовать дополнительный интерфейс той же категории.
        if (IsAssignable(source: item, target: success) != IsAssignable(source: handler, target: success))
            return false;

        return (item.TypeKind == TypeKind.Interface && !handler.IsSealed) ||
            (handler.TypeKind == TypeKind.Interface && !item.IsSealed);
    }

    private static bool IsOpen(ITypeSymbol type)
        => type switch
        {
            ITypeParameterSymbol or IErrorTypeSymbol => true,
            IArrayTypeSymbol array => IsOpen(type: array.ElementType),
            INamedTypeSymbol named => named.TypeArguments.Any(predicate: IsOpen) ||
                (named.ContainingType is { } parent && IsOpen(type: parent)),
            _ => false,
        };

    private bool IsAssignable(ITypeSymbol source, ITypeSymbol target)
    {
        Conversion conversion = compilation.ClassifyConversion(source: source, destination: target);
        return conversion.IsIdentity || conversion.IsBoxing || (conversion.IsImplicit && conversion.IsReference);
    }

    private static Location LocationOf(IInvocationOperation call)
    {
        if (call.Syntax is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax member })
            return member.Name.GetLocation();

        return call.Syntax.GetLocation();
    }
}
