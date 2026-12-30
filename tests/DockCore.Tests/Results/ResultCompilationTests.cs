using DockCore.Tests.Infrastructure;
using Microsoft.CodeAnalysis;

namespace DockCore.Tests.Results;

/// <summary>Компилятор проверяет категорию обработчика и тип возвращаемого значения.</summary>
public sealed class ResultCompilationTests
{
    /// <summary>Некорректная комбинация типов отклоняется в сборке потребителя.</summary>
    [Test]
    [Arguments(values: ["result.When.Success<AlreadyRegisteredError>(action: _ => { })", "CS0311"])]
    [Arguments(values: ["result.When.Failure<NodeRegistered>(action: _ => { })", "CS0311"])]
    [Arguments(values: ["result.When.Match<string>().Success<NodeRegistered>(handler: _ => 1)", "CS0029"])]
    public async Task InvalidHandler_ShouldNotCompile(string expression, string diagnosticId)
    {
        var diagnostics = ExternalCompilation.GetDiagnostics(source: $$"""
            using DockCore.Sdk.Results;
            using DockCore.Shared.Errors;
            using DockCore.Shared.Results;

            public static class Consumer
            {
                public static void Check(RegisterNodeResult result) => {{expression}};
            }
            """);
        bool rejected = diagnostics.Any(predicate: item =>
            item.Severity == DiagnosticSeverity.Error &&
            String.Equals(a: item.Id, b: diagnosticId, comparisonType: StringComparison.Ordinal));
        await Assert.That(value: rejected).IsTrue();
    }
}
