using DockCore.Shared.Pipelines;

namespace DockCore.Tests.Fixtures.Pipelines;

/// <summary>Добавляет скобки до и после вызова следующего звена.</summary>
internal sealed class BracketMiddleware : IPipelineMiddleware<string, string>
{
    /// <inheritdoc />
    public async Task<string> InvokeAsync(
        string input,
        IRequestHandler<string, string> next,
        CancellationToken cancellationToken)
    {
        string result = await next.HandleAsync(
            input: $"[{input}]",
            cancellationToken: cancellationToken
        );
        return $"<{result}>";
    }
}
