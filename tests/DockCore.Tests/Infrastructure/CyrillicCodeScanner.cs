using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace DockCore.Tests.Infrastructure;

/// <summary>
/// Roslyn-анализатор, выявляющий кириллицу в токенах C#-кода
/// при разрешении комментариев и XML-документации на русском.
/// </summary>
internal static class CyrillicCodeScanner
{
    private static readonly CSharpParseOptions ParseOptions = new CSharpParseOptions(
        languageVersion: LanguageVersion.Preview,
        documentationMode: DocumentationMode.Parse
    );

    /// <summary>
    /// Разбирает исходный код через Roslyn и возвращает список нарушений
    /// для токенов кода с кириллическими символами.
    /// </summary>
    public static List<string> FindViolations(string sourceText, string filePath)
    {
        SyntaxTree syntaxTree = CSharpSyntaxTree.ParseText(
            text: sourceText,
            options: ParseOptions,
            path: filePath
        );
        SyntaxNode root = syntaxTree.GetRoot();
        List<string> violations = [];

        foreach (SyntaxToken token in root.DescendantTokens(descendIntoTrivia: false))
        {
            if (!ContainsCyrillic(text: token.Text) && !ContainsCyrillic(text: token.ValueText))
                continue;

            FileLinePositionSpan lineSpan = token.GetLocation().GetLineSpan();
            LinePosition startPosition = lineSpan.StartLinePosition;
            int line = startPosition.Line + 1;
            int column = startPosition.Character + 1;
            violations.Add(item: $"{filePath}:{line}:{column} [{token.Kind()}] {token.Text}");
        }

        return violations;
    }

    /// <summary>
    /// Возвращает true, если переданный фрагмент текста содержит хотя бы один символ кириллицы.
    /// </summary>
    private static bool ContainsCyrillic(ReadOnlySpan<char> text)
    {
        foreach (char character in text)
        {
            if (IsCyrillic(character: character))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Проверяет принадлежность символа UTF-16 к диапазонам кириллицы Unicode BMP.
    /// </summary>
    private static bool IsCyrillic(char character)
    {
        return (int)character is (>= 0x0400 and <= 0x052F)
            or (>= 0x2DE0 and <= 0x2DFF)
            or (>= 0xA640 and <= 0xA69F)
            or (>= 0x1C80 and <= 0x1C8F);
    }
}
