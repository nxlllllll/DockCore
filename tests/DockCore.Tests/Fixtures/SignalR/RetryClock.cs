using System.Threading.Channels;
using Microsoft.Extensions.Time.Testing;

namespace DockCore.Tests.Fixtures.SignalR;

/// <summary>Позволяет тесту дождаться запланированной попытки подключения и запустить её.</summary>
internal sealed class RetryClock : FakeTimeProvider
{
    private readonly Channel<TimeSpan> _delays = Channel.CreateUnbounded<TimeSpan>();

    /// <summary>Была ли запланирована ещё одна попытка подключения.</summary>
    public bool HasPendingRetry => _delays.Reader.TryPeek(item: out _);

    /// <inheritdoc />
    public override ITimer CreateTimer(
        TimerCallback callback,
        object? state,
        TimeSpan dueTime,
        TimeSpan period)
    {
        ITimer timer = base.CreateTimer(
            callback: callback,
            state: state,
            dueTime: dueTime,
            period: period
        );
        // Polly создаёт таймер отмены отключённым и задаёт срок регистрации позже через Change.
        if (dueTime != Timeout.InfiniteTimeSpan)
            _delays.Writer.TryWrite(item: dueTime);

        return timer;
    }

    /// <summary>Возвращает длительность очередной запланированной задержки.</summary>
    public async Task<TimeSpan> WaitForRetryAsync(CancellationToken cancellationToken)
        => await _delays.Reader.ReadAsync(cancellationToken: cancellationToken);
}
