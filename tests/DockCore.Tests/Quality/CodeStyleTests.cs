using System.Text;
using DockCore.Tests.Infrastructure;

namespace DockCore.Tests.Quality;

/// <summary>Проверяет единый стиль C# в приложении, SDK и тестах.</summary>
public sealed class CodeStyleTests
{
    /// <summary>Проверяет все исходные файлы C# в каталогах проектов.</summary>
    [Test]
    public async Task AllCSharpFiles_ShouldFollowArgumentAndMethodBodyRules()
    {
        string root = RepositorySourceFiles.FindRepositoryRoot();
        List<string> files = RepositorySourceFiles.CollectCSharpFiles(repositoryRoot: root);
        await Assert.That(value: files.Count).IsPositive();
        List<string> violations = [];

        foreach (string file in files)
        {
            string path = Path.GetRelativePath(relativeTo: root, path: file).Replace(oldChar: '\\', newChar: '/');
            string source = await File.ReadAllTextAsync(path: file, encoding: Encoding.UTF8);
            violations.AddRange(collection: CodeStyleScanner.FindViolations(sourceText: source, filePath: path));
        }

        await Assert.That(value: violations).IsEmpty()
            .Because(message: String.Join(separator: Environment.NewLine, values: violations));
    }

    /// <summary>Проверяет координаты позиционных аргументов в разных видах вызовов.</summary>
    [Test]
    public async Task Scanner_ShouldReportEachPositionalArgument()
    {
        const string source = """
            [Sample(1)]
            class Example
            {
                void Run()
                {
                    Call(first: 1, 2);
                    var item = new Item("text");
                    Item other = new(3);
                    items.Select(x => x.Name);
                }
            }
            """;

        List<string> errors = CodeStyleScanner.FindViolations(sourceText: source, filePath: "Sample.cs");
        await Assert.That(value: errors.Count).IsEqualTo(expected: 5);
        await Assert.That(value: errors[0]).StartsWith(expected: "Sample.cs:1:9 ");
        await Assert.That(value: errors[1]).StartsWith(expected: "Sample.cs:6:24 ");
    }

    /// <summary>Отклоняет разрыв между стрелкой и выражением и неверный отступ.</summary>
    [Test]
    public async Task Scanner_ShouldRejectMisplacedArrows()
    {
        const string source = """
            class Example
            {
                int Trailing() =>
                    2;
                int Detached()
                    =>
                    3;
                void Run()
                {
                    int Local()
                    => 4;
                }
            }
            """;

        List<string> errors = CodeStyleScanner.FindViolations(sourceText: source, filePath: "Sample.cs");
        await Assert.That(value: errors.Count).IsEqualTo(expected: 3);
        await Assert.That(value: errors[0]).StartsWith(expected: "Sample.cs:3:20 ");
    }

    /// <summary>Сохраняет авторскую компоновку сигнатуры и начала выражения.</summary>
    [Test]
    public async Task Scanner_ShouldAcceptInlineAndWrappedExpressionBodies()
    {
        const string source = """
            class Example
            {
                int Inline() => 1;
                int[] Values() => [
                    1, 2,
                ];
                int Read() => GetValue(
                    key: "Host"
                );
                int Sum(
                    int first,
                    int second
                ) => Add(
                    left: first,
                    right: second
                );
            }
            """;

        List<string> errors = CodeStyleScanner.FindViolations(sourceText: source, filePath: "Sample.cs");
        await Assert.That(value: errors).IsEmpty();
    }

    /// <summary>Отличает методы от лямбд и вызовы от индексации и nameof.</summary>
    [Test]
    public async Task Scanner_ShouldAcceptNamedArgumentsAndCorrectlyWrappedMethods()
    {
        const string source = """
            [Sample(id: 1, Enabled = true)]
            class Example
            {
                string Name => nameof(Example);
                string First<T>(T[] items)
                    where T : class
                    => items.Select(selector: x => x.ToString()).ToArray()[0];

                void Run()
                {
                    // Call(1);
                    string Local()
                        => "Call(2)";
                    Item item = new(name: Local());
                    Call(values: [1, 2]);
                    var fields = new Dictionary<string, string> { ["Host"] = "HOME-PC" };
                    Log(message: $"Host = {fields["Host"]}");
                }
            }
            """;

        List<string> errors = CodeStyleScanner.FindViolations(sourceText: source, filePath: "Sample.cs");
        await Assert.That(value: errors).IsEmpty();
    }
}
