using System.Text;
using DockCore.Tests.Infrastructure;

namespace DockCore.Tests.Quality;

/// <summary>
/// Проверяет отсутствие кириллицы в токенах C#-кода во всём репозитории и корректность работы Roslyn-сканера.
/// </summary>
public sealed class CodeLanguageTests
{
    /// <summary>Ни один исходный файл C# в репозитории не содержит кириллицу в токенах кода.</summary>
    [Test]
    public async Task AllCSharpFiles_ShouldNotContainCyrillicInCodeTokens()
    {
        string repositoryRoot = RepositorySourceFiles.FindRepositoryRoot();
        List<string> sourceFiles = RepositorySourceFiles.CollectCSharpFiles(repositoryRoot: repositoryRoot);
        List<string> violations = [];

        await Assert.That(value: sourceFiles.Count).IsPositive();

        foreach (string filePath in sourceFiles)
        {
            string sourceText = await File.ReadAllTextAsync(path: filePath, encoding: Encoding.UTF8);
            string relativePath = Path.GetRelativePath(
                relativeTo: repositoryRoot,
                path: filePath
            ).Replace(oldChar: '\\', newChar: '/');
            List<string> fileViolations = CyrillicCodeScanner.FindViolations(
                sourceText: sourceText,
                filePath: relativePath
            );
            violations.AddRange(collection: fileViolations);
        }

        string failureDetails = String.Join(separator: Environment.NewLine, values: violations);
        await Assert.That(value: violations).IsEmpty().Because(message: failureDetails);
    }

    /// <summary>Сканер допускает кириллицу в обычных комментариях и XML-документации.</summary>
    [Test]
    public async Task Scanner_ShouldIgnoreCyrillicInCommentsAndXmlSummaries()
    {
        string cyrillicWord = BuildSampleCyrillicWord();
        string sourceText = $$"""
            namespace Sample;

            /// <summary>
            /// {{cyrillicWord}} summary documentation.
            /// </summary>
            public sealed class EnglishClass
            {
                // {{cyrillicWord}} single-line comment
                /* {{cyrillicWord}} multi-line comment */
                /** {{cyrillicWord}} multi-line doc comment */
                public string GetGreeting() => "Hello, world!";
            }
        """;

        List<string> violations = CyrillicCodeScanner.FindViolations(sourceText: sourceText, filePath: "Sample.cs");

        await Assert.That(value: violations).IsEmpty();
    }

    /// <summary>Сканер находит кириллицу в строковых, символьных, escape-литералах и идентификаторах.</summary>
    [Test]
    public async Task Scanner_ShouldDetectCyrillicInStringCharEscapeAndIdentifierTokens()
    {
        string cyrillicWord = BuildSampleCyrillicWord();
        string sourceText = $$""""
            namespace Sample;

            public sealed class {{cyrillicWord}}Type
            {
                public string Regular = "{{cyrillicWord}}";
                public string Verbatim = @"{{cyrillicWord}}";
                public string Interpolated = $"prefix {{cyrillicWord}} {1}";
                public string Raw = """{{cyrillicWord}}""";
                public string Escaped = "\u041F\u0440\u0438\u0432\u0435\u0442";
                public char Letter = '{{cyrillicWord[0]}}';
            }
        """";

        List<string> violations = CyrillicCodeScanner.FindViolations(sourceText: sourceText, filePath: "Sample.cs");

        await Assert.That(value: violations.Count).IsEqualTo(expected: 7);
    }

    /// <summary>
    /// Собирает тестовое слово на кириллице из кодов символов, чтобы сам тестовый
    /// файл не содержал кириллических литералов.
    /// </summary>
    private static string BuildSampleCyrillicWord() => new string(value:
    [
        (char)0x041F,
        (char)0x0440,
        (char)0x0438,
        (char)0x0432,
        (char)0x0435,
        (char)0x0442,
    ]);
}
