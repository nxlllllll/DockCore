namespace DockCore.Shared.Pipelines;

/// <summary>Обработчик запроса или собранный конвейер.</summary>
public interface IRequestHandler<TRequest, TResult>
{
    /// <summary>Обрабатывает запрос и возвращает результат.</summary>
    Task<TResult> HandleAsync(TRequest input, CancellationToken cancellationToken);
}
