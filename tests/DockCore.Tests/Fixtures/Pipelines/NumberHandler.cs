using System.Globalization;
using DockCore.Shared.Pipelines;

namespace DockCore.Tests.Fixtures.Pipelines;

/// <summary>Возвращает текстовое представление числа.</summary>
internal sealed class NumberHandler : IRequestHandler<int, string>
{
    /// <inheritdoc />
    public Task<string> HandleAsync(int input, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(result: input.ToString(provider: CultureInfo.InvariantCulture));
    }
}
