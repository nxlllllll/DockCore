namespace DockCore.Shared.Pipelines;

/// <summary>Звено конвейера, которое может изменить тип запроса для следующего обработчика.</summary>
public interface IPipelineMiddleware<TRequest, TNextRequest, TResult>
{
    /// <summary>Передаёт запрос следующему обработчику или завершает обработку досрочно.</summary>
    Task<TResult> InvokeAsync(
        TRequest input,
        IRequestHandler<TNextRequest, TResult> next,
        CancellationToken cancellationToken
    );
}
