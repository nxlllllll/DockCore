using Microsoft.Extensions.DependencyInjection;

namespace DockCore.Shared.Pipelines;

/// <summary>Регистрация конвейеров обработки запросов в DI.</summary>
public static class PipelineServiceCollectionExtensions
{
    /// <summary>Начинает описание конвейера с одним экземпляром на контейнер.</summary>
    public static PipelineBuilder<TRequest, TResult> AddSingletonPipeline<TRequest, TResult>(
        this IServiceCollection services
    ) => new PipelineBuilder<TRequest, TResult>.Root(services: services);
}
