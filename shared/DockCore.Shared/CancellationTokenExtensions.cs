namespace DockCore.Shared;

/// <summary>Вспомогательные расширения для работы с <see cref="CancellationToken" />.</summary>
public static class CancellationTokenExtensions
{
    /// <summary>Создаёт область ожидания, ограничивающую исходный токен указанным таймаутом.</summary>
    public static TimeoutScope WithTimeout(
        this CancellationToken cancellationToken,
        TimeSpan delay,
        TimeProvider? timeProvider = null
    ) => new TimeoutScope(
        delay: delay,
        timeProvider: timeProvider ?? TimeProvider.System,
        caller: cancellationToken
    );
}
