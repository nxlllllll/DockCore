namespace DockCore.Shared.Pipelines;

/// <summary>Звено конвейера, сохраняющее тип запроса.</summary>
public interface IPipelineMiddleware<TRequest, TResult>
    : IPipelineMiddleware<TRequest, TRequest, TResult>
{ }
