using System.Threading.Channels;
using Microsoft.Extensions.Logging;

namespace DockCore.Tests.Fixtures.SignalR;

/// <summary>Позволяет дождаться записи хаба или агента без опроса по таймеру.</summary>
internal sealed class AgentHubLog<T> : ILogger<T>
{
    private readonly Channel<string> _messages = Channel.CreateUnbounded<string>();

    /// <summary>Возвращает следующую запись хаба.</summary>
    public async Task<string> ReadAsync(CancellationToken cancellationToken)
        => await _messages.Reader.ReadAsync(cancellationToken: cancellationToken);

    /// <inheritdoc />
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull
        => null;

    /// <inheritdoc />
    public bool IsEnabled(LogLevel logLevel)
        => true;

    /// <inheritdoc />
    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
        => _messages.Writer.TryWrite(item: formatter(arg1: state, arg2: exception));
}
