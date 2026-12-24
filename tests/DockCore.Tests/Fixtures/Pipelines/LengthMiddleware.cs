using DockCore.Shared.Pipelines;

namespace DockCore.Tests.Fixtures.Pipelines;

/// <summary>Передаёт длину строки и завершает обработку пустого запроса.</summary>
internal sealed class LengthMiddleware : IPipelineMiddleware<string, int, string>
{
    /// <inheritdoc />
    public async Task<string> InvokeAsync(
        string input,
        IRequestHandler<int, string> next,
        CancellationToken cancellationToken)
    {
        if (input.Length == 0)
            return "empty";

        string result = await next.HandleAsync(
            input: input.Length,
            cancellationToken: cancellationToken
        );
        return $"length={result}";
    }
}
