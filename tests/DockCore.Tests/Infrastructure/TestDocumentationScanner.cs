using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace DockCore.Tests.Infrastructure;

/// <summary>Проверяет наличие непустых XML-комментариев summary у тестовых классов и методов.</summary>
internal static class TestDocumentationScanner
{
    /// <summary>Возвращает список тестовых классов и методов без XML-описания.</summary>
    public static List<string> FindMissingSummaries(string sourceText, string filePath)
    {
        SyntaxTree tree = CSharpSyntaxTree.ParseText(text: sourceText, path: filePath);
        SyntaxNode root = tree.GetRoot();
        List<string> missing = [];

        foreach (ClassDeclarationSyntax type in root.DescendantNodes().OfType<ClassDeclarationSyntax>())
        {
            List<MethodDeclarationSyntax> tests = type.Members
                .OfType<MethodDeclarationSyntax>()
                .Where(predicate: HasTestAttribute)
                .ToList();

            if (tests.Count == 0)
                continue;

            if (!HasSummary(member: type))
                missing.Add(item: FormatViolation(filePath: filePath, token: type.Identifier, kind: "class"));

            foreach (MethodDeclarationSyntax method in tests)
            {
                if (!HasSummary(member: method))
                    missing.Add(item: FormatViolation(filePath: filePath, token: method.Identifier, kind: "test"));
            }
        }

        return missing;
    }

    private static bool HasTestAttribute(MethodDeclarationSyntax method)
        => method.AttributeLists
            .SelectMany(selector: static list => list.Attributes)
            .Any(predicate: static attribute => IsTestAttributeName(name: attribute.Name.ToString()));

    private static bool IsTestAttributeName(string name)
    {
        int dot = name.LastIndexOf(value: '.');
        string simple = name;
        if (dot >= 0)
            simple = name[(dot + 1)..];
        return String.Equals(a: simple, b: "Test", comparisonType: StringComparison.Ordinal)
            || String.Equals(a: simple, b: "TestAttribute", comparisonType: StringComparison.Ordinal);
    }

    private static bool HasSummary(MemberDeclarationSyntax member)
    {
        foreach (SyntaxTrivia trivia in member.GetLeadingTrivia())
        {
            if (trivia.GetStructure() is not DocumentationCommentTriviaSyntax doc)
                continue;

            foreach (XmlElementSyntax element in doc.Content.OfType<XmlElementSyntax>())
            {
                if (!String.Equals(
                    a: element.StartTag.Name.LocalName.ValueText,
                    b: "summary",
                    comparisonType: StringComparison.Ordinal))
                    continue;

                string text = String.Concat(
                    values: element.Content.Select(selector: static node => node.ToString())
                ).Replace(oldValue: "///", newValue: String.Empty, comparisonType: StringComparison.Ordinal).Trim();

                if (!String.IsNullOrWhiteSpace(value: text))
                    return true;
            }
        }

        return false;
    }

    private static string FormatViolation(string filePath, SyntaxToken token, string kind)
    {
        FileLinePositionSpan span = token.GetLocation().GetLineSpan();
        int line = span.StartLinePosition.Line + 1;
        return $"{filePath}:{line} missing <summary> on {kind} {token.ValueText}";
    }
}
