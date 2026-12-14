using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace DockCore.Tests.Infrastructure;

/// <summary>Проверяет именованные аргументы и перенос тела метода по дереву синтаксиса C#.</summary>
internal static class CodeStyleScanner
{
    private static readonly CSharpParseOptions ParseOptions = new CSharpParseOptions(
        languageVersion: LanguageVersion.Preview
    );

    internal static List<string> FindViolations(string sourceText, string filePath)
    {
        SyntaxTree tree = CSharpSyntaxTree.ParseText(text: sourceText, options: ParseOptions, path: filePath);
        List<string> violations = [];

        foreach (SyntaxNode node in tree.GetRoot().DescendantNodes())
        {
            switch (node)
            {
                case ArgumentSyntax
                {
                    NameColon: null, Parent: ArgumentListSyntax
                    {
                        Parent: not InvocationExpressionSyntax
                        {
                            Expression: IdentifierNameSyntax { Identifier.Text: "nameof" },
                        },
                    }
                }:
                case AttributeArgumentSyntax { NameColon: null, NameEquals: null }:
                    violations.Add(item: $"{GetPosition(node: node)} Name this argument.");
                    break;

                case ArrowExpressionClauseSyntax
                {
                    Parent: MethodDeclarationSyntax or LocalFunctionStatementSyntax,
                } body when !HasCorrectArrowPlacement(body: body):
                    violations.Add(item:
                        $"{GetPosition(node: body)} Keep '=> expression' together. " +
                        "Use a four-space indent when the arrow starts a new line."
                    );
                    break;
            }
        }

        return violations;
    }

    private static bool HasCorrectArrowPlacement(ArrowExpressionClauseSyntax body)
    {
        SyntaxToken arrow = body.ArrowToken;
        LinePosition declaration = body.Parent!.GetFirstToken().GetLocation().GetLineSpan().StartLinePosition;
        LinePosition signatureEnd = arrow.GetPreviousToken().GetLocation().GetLineSpan().EndLinePosition;
        LinePosition start = arrow.GetLocation().GetLineSpan().StartLinePosition;
        LinePosition expression = body.Expression.GetLocation().GetLineSpan().StartLinePosition;

        if (start.Line != expression.Line)
            return false;

        if (start.Line == signatureEnd.Line)
            return true;

        return start.Line == signatureEnd.Line + 1 && start.Character == declaration.Character + 4;
    }

    private static string GetPosition(SyntaxNode node)
    {
        FileLinePositionSpan span = node.GetLocation().GetLineSpan();
        return String.Create(
            provider: CultureInfo.InvariantCulture,
            handler: $"{span.Path}:{span.StartLinePosition.Line + 1}:{span.StartLinePosition.Character + 1}"
        );
    }
}
