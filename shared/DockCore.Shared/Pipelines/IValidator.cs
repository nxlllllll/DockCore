namespace DockCore.Shared.Pipelines;

/// <summary>Проверяет запрос и возвращает типизированную ошибку при отказе.</summary>
public interface IValidator<TRequest, TError>
    where TError : class
{
    /// <summary>Возвращает ошибку проверки или null, если запрос допустим.</summary>
    ValueTask<TError?> ValidateAsync(TRequest request, CancellationToken cancellationToken);
}
