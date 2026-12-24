using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DockCore.Shared.Pipelines;

/// <summary>Описывает конвейер от входного запроса до конечного обработчика.</summary>
public abstract class PipelineBuilder<TRequest, TResult>
{
    private readonly IServiceCollection _services;

    private PipelineBuilder(IServiceCollection services)
        => _services = services;

    /// <summary>Добавляет звено, сохраняющее тип запроса.</summary>
    public PipelineBuilder<TRequest, TResult> Use<TMiddleware>()
        where TMiddleware : class, IPipelineMiddleware<TRequest, TRequest, TResult>
        => Transform<TMiddleware, TRequest>();

    /// <summary>Добавляет звено, передающее следующему обработчику новый тип запроса.</summary>
    public PipelineBuilder<TNextRequest, TResult> Transform<TMiddleware, TNextRequest>()
        where TMiddleware : class, IPipelineMiddleware<TRequest, TNextRequest, TResult>
        => new MiddlewareRegistration<TMiddleware, TNextRequest>(previous: this);

    /// <summary>Завершает описание и регистрирует конвейер для исходного типа запроса.</summary>
    public abstract IServiceCollection HandleWith<THandler>()
        where THandler : class, IRequestHandler<TRequest, TResult>;

    private ServiceDescriptor? FindRegistration<TService>()
    {
        // При разрешении одиночного сервиса DI выбирает последнюю регистрацию без ключа.
        for (int i = _services.Count - 1; i >= 0; i--)
        {
            ServiceDescriptor descriptor = _services[i];
            if (!descriptor.IsKeyedService && descriptor.ServiceType == typeof(TService))
                return descriptor;
        }

        return null;
    }

    private void EnsureSingleton<TService>()
    {
        if (FindRegistration<TService>() is not { Lifetime: not ServiceLifetime.Singleton } descriptor)
            return;

        throw new InvalidOperationException(
            message: $"Singleton pipeline cannot use '{typeof(TService)}' " +
                     $"registered as {descriptor.Lifetime}."
        );
    }

    internal sealed class Root(IServiceCollection services)
        : PipelineBuilder<TRequest, TResult>(services: services)
    {
        /// <inheritdoc />
        public override IServiceCollection HandleWith<THandler>()
        {
            if (FindRegistration<IRequestHandler<TRequest, TResult>>() is not { } existing)
                return _services.AddSingleton<IRequestHandler<TRequest, TResult>, THandler>();

            throw new InvalidOperationException(
                message: $"A handler for '{existing.ServiceType}' is already registered."
            );
        }
    }

    private sealed class MiddlewareRegistration<TMiddleware, TNextRequest>(
        PipelineBuilder<TRequest, TResult> previous
    ) : PipelineBuilder<TNextRequest, TResult>(services: previous._services)
        where TMiddleware : class, IPipelineMiddleware<TRequest, TNextRequest, TResult>
    {
        /// <inheritdoc />
        public override IServiceCollection HandleWith<THandler>()
        {
            EnsureSingleton<TMiddleware>();
            EnsureSingleton<THandler>();

            // От конечного обработчика к корню собираем типы звеньев. Экземпляры создаст контейнер.
            IServiceCollection services = previous.HandleWith<PipelineStep<THandler>>();
            services.TryAddSingleton<TMiddleware>();
            services.TryAddSingleton<THandler>();
            return services;
        }

        private sealed class PipelineStep<THandler>(
            TMiddleware middleware,
            THandler next
        ) : IRequestHandler<TRequest, TResult>
            where THandler : class, IRequestHandler<TNextRequest, TResult>
        {
            /// <inheritdoc />
            public async Task<TResult> HandleAsync(
                TRequest input,
                CancellationToken cancellationToken
            ) => await middleware.InvokeAsync(
                input: input,
                next: next,
                cancellationToken: cancellationToken
            );
        }
    }
}
