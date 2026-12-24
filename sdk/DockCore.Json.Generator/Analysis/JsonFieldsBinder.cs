using DockCore.Json.Generator.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace DockCore.Json.Generator.Analysis;

/// <summary>Разбирает OnUnknown до связывания внешней цепочки с UnknownFields.</summary>
internal static class JsonFieldsBinder
{
    internal static SyntaxTree? BindUnknown(
        IOperation result,
        INamedTypeSymbol contract,
        Compilation compilation,
        CancellationToken cancellationToken)
    {
        foreach (IOperation operation in result.DescendantsAndSelf())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (operation is not IInvalidOperation
                {
                    Syntax: InvocationExpressionSyntax
                    {
                        Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "OnUnknown" },
                    },
                } ||
                operation.ChildOperations.LastOrDefault() is not IAnonymousFunctionOperation lambda ||
                lambda.Body.ReturnedValue() is not IInvocationOperation { TargetMethod.Name: "Create" } create ||
                !IsGeneratedType(call: create, expected: JsonFactoryModel.UnknownFieldsName, fieldsTree: null))
                continue;

            var analyzer = new JsonDefinitionAnalyzer(compilation: compilation, cancellationToken: cancellationToken);
            if (analyzer.Analyze(expression: create, parameter: lambda.Symbol.Parameters[0])
                is not JsonObjectModel model)
                return null;

            string declaration = JsonConverterEmitter.RenderFields(name: JsonFactoryModel.UnknownFieldsName,
                model: model);
            string scope = String.Empty;
            if (!contract.ContainingNamespace.IsGlobalNamespace)
                scope = $"namespace {contract.ContainingNamespace.ToDisplayString()};";

            return CSharpSyntaxTree.ParseText(
                text: $"{scope} partial class @{contract.Name} {{ {declaration} }}",
                options: (CSharpParseOptions)result.Syntax.SyntaxTree.Options,
                cancellationToken: cancellationToken);
        }

        return null;
    }

    internal static bool IsGeneratedType(IInvocationOperation call, string expected, SyntaxTree? fieldsTree)
    {
        if (call.Syntax is not InvocationExpressionSyntax
            {
                Expression: MemberAccessExpressionSyntax { Name: GenericNameSyntax generic },
            } ||
            generic.TypeArgumentList.Arguments.Count != 1 ||
            generic.TypeArgumentList.Arguments[0] is not IdentifierNameSyntax identifier ||
            !String.Equals(a: identifier.Identifier.ValueText, b: expected, comparisonType: StringComparison.Ordinal))
            return false;

        ClassDeclarationSyntax? contract = call.Syntax.FirstAncestorOrSelf<ClassDeclarationSyntax>();
        if (contract is null || !contract.Modifiers.Any(kind: SyntaxKind.PartialKeyword) ||
            String.Equals(a: contract.Identifier.ValueText, b: expected, comparisonType: StringComparison.Ordinal))
            return false;

        ITypeSymbol type = call.TargetMethod.TypeArguments[0];
        return type is IErrorTypeSymbol { CandidateSymbols.IsEmpty: true } ||
            fieldsTree is not null && type.DeclaringSyntaxReferences.Any(predicate: x => x.SyntaxTree == fieldsTree);
    }
}
