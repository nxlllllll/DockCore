using System.Collections.Immutable;
using System.Globalization;
using DockCore.Results.Analyzers;
using DockCore.Tests.Infrastructure;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace DockCore.Tests.Results;

/// <summary>Проверяет диагностики в коде потребителя SDK и готовых объединений Shared.</summary>
public sealed class ResultAnalyzerTests
{
    private const string Preamble = """
        using DockCore.Sdk.Results;
        using DockCore.Sdk.Modules.Errors;
        using DockCore.Shared.Results;
        using DockCore.Shared.Errors;

        sealed record Cached : ISuccessResult;
        union Successes(NodeRegistered, Cached) : IResult;
        union Failures(AlreadyRegisteredError, NodeOfflineError) : IResult;

        """;

    /// <summary>Диагностика указывает на вариант с отсутствующей или двойной категорией.</summary>
    [Test]
    public async Task Union_ShouldClassifyEachCaseIndependently()
    {
        const string source = Preamble + """
            sealed record Unknown : IResultCase;
            sealed record Both(string Code, string Message) : ISuccessResult, IFaultedResult;
            union Invalid(NodeRegistered, Unknown, Both) : IResult;
            union Unrelated(string, int);
            """;
        var diagnostics = await AnalyzeAsync(source: source);
        await Assert.That(value: diagnostics.Length).IsEqualTo(expected: 2);
        await CheckDiagnosticAsync(diagnostics: diagnostics, source: source, id: "DCRES001", text: "Unknown");
        await CheckDiagnosticAsync(diagnostics: diagnostics, source: source, id: "DCRES002", text: "Both");
    }

    /// <summary>Недостижимая ветка определяется по вариантам конкретного объединения.</summary>
    [Test]
    [Arguments(values: ["register.When.Success<Cached>(action: _ => { })", "Success<Cached>"])]
    [Arguments(values: ["errors.When.Success(action: () => { })", "Success"])]
    [Arguments(values: ["ok.When.Failure(action: _ => { })", "Failure"])]
    [Arguments(values: ["agent.When.Failure<AlreadyRegisteredError>(action: _ => { })",
        "Failure<AlreadyRegisteredError>"])]
    [Arguments(values: ["register.When.Match<int>().Failure<ModuleError>(handler: _ => 1)", "Failure<ModuleError>"])]
    public async Task Handler_ShouldRejectImpossibleCases(string expression, string text)
    {
        string source = Preamble + $$"""
            static class Consumer
            {
                static void Run(RegisterNodeResult register, AgentCallResult agent, Successes ok, Failures errors)
                    => {{expression}};
            }
            """;
        var diagnostics = await AnalyzeAsync(source: source);
        await Assert.That(value: diagnostics.Length).IsEqualTo(expected: 1);
        await CheckDiagnosticAsync(diagnostics: diagnostics, source: source, id: "DCRES003", text: text);
    }

    /// <summary>В Match перекрытие учитывает как базовый тип, так и несколько предыдущих веток.</summary>
    [Test]
    public async Task Match_ShouldReportOnlyFullyShadowedHandlers()
    {
        const string source = Preamble + """
            static class Consumer
            {
                static int Register(RegisterNodeResult result)
                    => result.When.Match<int>()
                        .Failure<OperationError>(handler: _ => 1)
                        .Failure<ValidationFailedError>(handler: _ => 2)
                        .Otherwise(value: 3);

                static int Read(Successes result)
                    => result.When.Match<int>()
                        .Success<Cached>(handler: _ => 1)
                        .Success<NodeRegistered>(handler: _ => 2)
                        .Success<ISuccessResult>(handler: _ => 3)
                        .Resolve();
            }
            """;
        var diagnostics = await AnalyzeAsync(source: source);
        await Assert.That(value: diagnostics.Length).IsEqualTo(expected: 2);
        foreach (Diagnostic diagnostic in diagnostics)
            await Assert.That(value: diagnostic.Id).IsEqualTo(expected: "DCRES004");

        string[] names = diagnostics
            .Select(selector: item => source[item.Location.SourceSpan.Start..item.Location.SourceSpan.End])
            .ToArray();
        await Assert.That(value: names).Contains(expected: "Failure<ValidationFailedError>");
        await Assert.That(value: names).Contains(expected: "Success<ISuccessResult>");
    }

    /// <summary>Действие When и обработка подкласса не покрывают базовый вариант в Resolve.</summary>
    [Test]
    public async Task Resolve_ShouldListOnlyUncoveredCases()
    {
        const string source = Preamble + """
            static class Consumer
            {
                static int Register(RegisterNodeResult result)
                    => result.When.Failure<OperationError>(action: _ => { })
                        .Match<int>()
                        .Success<NodeRegistered>(handler: _ => 1)
                        .Failure<ValidationFailedError>(handler: _ => 2)
                        .Resolve();
            }
            """;
        var diagnostics = await AnalyzeAsync(source: source);
        Diagnostic diagnostic = diagnostics.Single();
        await CheckDiagnosticAsync(diagnostics: diagnostics, source: source, id: "DCRES005", text: "Resolve");
        string message = diagnostic.GetMessage(formatProvider: CultureInfo.InvariantCulture);
        await Assert.That(value: message).EndsWith(expected: "OperationError");
    }

    /// <summary>Разрешены пересекающиеся действия, частичное перекрытие и запасные значения.</summary>
    [Test]
    public async Task Flow_ShouldAllowValidChainsAndOpaqueMatches()
    {
        const string source = Preamble + """
            static class Consumer
            {
                static int Register(RegisterNodeResult result)
                    => result.When.Failure<OperationError>(action: _ => { })
                        .Failure<ValidationFailedError>(action: _ => { })
                        .Match<int>()
                        .Failure<ValidationFailedError>(handler: _ => 1)
                        .Failure<OperationError>(handler: _ => 2)
                        .Success<NodeRegistered>(handler: _ => 3)
                        .Resolve();

                static int Read(Successes result)
                    => result.When.Match<int>().Success<Cached>(handler: _ => 1).Otherwise(value: 0);

                static int Error(Failures result)
                    => result.When.Match<int>().Failure<OperationError>(handler: _ => 1).Resolve();

                static int Other(ResultMatch<int> partial) => partial.Resolve();
            }
            """;
        await Assert.That(value: await AnalyzeAsync(source: source)).IsEmpty();
    }

    /// <summary>Открытый тип обработчика может совпасть после подстановки параметра.</summary>
    [Test]
    public async Task Handler_ShouldSkipUnresolvedTypeArguments()
    {
        const string source = Preamble + """
            sealed record Value<T> : ISuccessResult;
            union Lookup(Value<int>, NodeOfflineError) : IResult;

            static class Consumer
            {
                static int Read<T>(Lookup result)
                    => result.When.Success<Value<T>>(action: _ => { })
                        .Match<int>()
                        .Success<Value<T>>(handler: _ => 1)
                        .Failure<IFaultedResult>(handler: _ => 0)
                        .Resolve();
            }
            """;
        await Assert.That(value: await AnalyzeAsync(source: source)).IsEmpty();
    }

    /// <summary>Имена пропущенных вариантов перечисляются в порядке их объявления.</summary>
    [Test]
    public async Task Resolve_ShouldRecognizeStructCasesAndReportMissingVariants()
    {
        const string source = Preamble + """
            readonly record struct Found : ISuccessResult;
            union Lookup(Found, Cached, NodeRegistered) : IResult;
            static class Consumer
            {
                static int Read(Lookup result)
                    => result.When.Match<int>()
                        .Success<Found>(handler: _ => 1)
                        .Resolve();
            }
            """;
        Diagnostic diagnostic = (await AnalyzeAsync(source: source)).Single();
        await Assert.That(value: diagnostic.Id).IsEqualTo(expected: "DCRES005");
        string message = diagnostic.GetMessage(formatProvider: CultureInfo.InvariantCulture);
        await Assert.That(value: message).EndsWith(expected: "Cached, NodeRegistered");
    }

    private static async Task CheckDiagnosticAsync(
        ImmutableArray<Diagnostic> diagnostics,
        string source,
        string id,
        string text)
    {
        Diagnostic item = diagnostics.Single(predicate: error =>
            String.Equals(a: error.Id, b: id, comparisonType: StringComparison.Ordinal));
        await Assert.That(value: item.Severity).IsEqualTo(expected: DiagnosticSeverity.Error);
        await Assert.That(value: source[item.Location.SourceSpan.Start..item.Location.SourceSpan.End])
            .IsEqualTo(expected: text);
    }

    private static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string source)
    {
        Compilation compilation = ExternalCompilation.Create(source: source);
        var errors = compilation.GetDiagnostics().Where(predicate: item => item.Severity == DiagnosticSeverity.Error);
        await Assert.That(value: errors).IsEmpty();
        return await compilation.WithAnalyzers(analyzers: [new ResultAnalyzer()]).GetAnalyzerDiagnosticsAsync();
    }
}
