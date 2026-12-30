namespace DockCore.Shared;

/// <summary>
/// Связывает исходный токен отмены с таймером и позволяет отличить таймаут от отмены вызывающего.
/// </summary>
public sealed class TimeoutScope : IDisposable
{
    private readonly CancellationToken _caller;
    private readonly CancellationTokenSource? _timeout;
    private readonly CancellationTokenSource? _linked;

    internal TimeoutScope(
        TimeSpan delay,
        TimeProvider timeProvider,
        CancellationToken caller)
    {
        _caller = caller;
        if (delay == Timeout.InfiniteTimeSpan)
            return;

        _timeout = new CancellationTokenSource(delay: delay, timeProvider: timeProvider);
        _linked = CancellationTokenSource.CreateLinkedTokenSource(
            token1: caller,
            token2: _timeout.Token
        );
    }

    /// <summary>Объединённый токен отмены для вызываемой операции.</summary>
    public CancellationToken Token => _linked?.Token ?? _caller;

    /// <summary>Истина, если истёк именно таймаут, а исходный токен ещё не отменён.</summary>
    public bool IsTimedOut
        => !_caller.IsCancellationRequested && _timeout is { IsCancellationRequested: true };

    /// <inheritdoc />
    public void Dispose()
    {
        _linked?.Dispose();
        _timeout?.Dispose();
    }
}
