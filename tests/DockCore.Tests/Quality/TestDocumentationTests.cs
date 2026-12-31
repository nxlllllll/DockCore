using System.Text;
using DockCore.Tests.Infrastructure;

namespace DockCore.Tests.Quality;

/// <summary>Проверяет, что каждый тестовый класс и каждый тест снабжены XML-описанием для каталога.</summary>
public sealed class TestDocumentationTests
{
    /// <summary>Все тестовые классы и методы с атрибутом Test должны иметь непустой summary.</summary>
    [Test]
    public async Task AllTests_ShouldHaveXmlSummary()
    {
        string root = RepositorySourceFiles.FindRepositoryRoot();
        string testsPrefix = Path.Combine(path1: root, path2: "tests", path3: "DockCore.Tests") + Path.DirectorySeparatorChar;
        List<string> files = RepositorySourceFiles.CollectCSharpFiles(repositoryRoot: root)
            .Where(predicate: file => file.StartsWith(value: testsPrefix, comparisonType: StringComparison.OrdinalIgnoreCase))
            .ToList();
        await Assert.That(value: files.Count).IsPositive();

        List<string> missing = [];
        foreach (string file in files)
        {
            string relative = Path.GetRelativePath(relativeTo: root, path: file).Replace(oldChar: '\\', newChar: '/');
            string source = await File.ReadAllTextAsync(path: file, encoding: Encoding.UTF8);
            missing.AddRange(collection: TestDocumentationScanner.FindMissingSummaries(
                sourceText: source,
                filePath: relative
            ));
        }

        await Assert.That(value: missing).IsEmpty()
            .Because(message: String.Join(separator: Environment.NewLine, values: missing));
    }

    /// <summary>Сканер находит отсутствующий и пустой summary на классе и тестовом методе.</summary>
    [Test]
    public async Task Scanner_ShouldReportMissingAndEmptySummaries()
    {
        const string source = """
            public sealed class UndocumentedTests
            {
                [Test]
                public void MissingSummary() { }

                /// <summary>   </summary>
                [Test]
                public void EmptySummary() { }

                /// <summary>Valid summary.</summary>
                [Test]
                public void ValidSummary() { }
            }
            """;

        List<string> errors = TestDocumentationScanner.FindMissingSummaries(
            sourceText: source,
            filePath: "SampleTests.cs"
        );

        await Assert.That(value: errors.Count).IsEqualTo(expected: 3);
        await Assert.That(value: errors[0]).Contains(expected: "class UndocumentedTests");
        await Assert.That(value: errors[1]).Contains(expected: "test MissingSummary");
        await Assert.That(value: errors[2]).Contains(expected: "test EmptySummary");
    }
}
