using Microsoft.Extensions.Options;
using Polly;
using Polly.Retry;
using ZLogger;

namespace DockCore.Agent.SignalR;

/// <summary>Создаёт стратегии повторного подключения и ожидания регистрации узла.</summary>
internal sealed class AgentHubPolicies(
    IOptions<AgentHubOptions> settings,
    TimeProvider timeProvider,
    ILogger<AgentHubPolicies> logger)
{
    /// <summary>Создаёт стратегию повторов до успешной регистрации или остановки агента.</summary>
    public ResiliencePipeline CreateRetry()
    {
        AgentHubOptions options = settings.Value;
        RetryStrategyOptions retry = new RetryStrategyOptions
        {
            MaxRetryAttempts = Int32.MaxValue,
            Delay = options.RetryDelay,
            MaxDelay = options.MaxRetryDelay,
            BackoffType = DelayBackoffType.Exponential,
            UseJitter = options.UseJitter,
            ShouldHandle = ShouldRetry,
            OnRetry = OnRetryAsync,
        };

        ResiliencePipelineBuilder builder = new ResiliencePipelineBuilder { TimeProvider = timeProvider };
        return builder.AddRetry(options: retry).Build();
    }

    /// <summary>Ограничивает время одной попытки регистрации на открытом соединении.</summary>
    public ResiliencePipeline CreateRegistrationTimeout()
    {
        ResiliencePipelineBuilder builder = new ResiliencePipelineBuilder { TimeProvider = timeProvider };
        return builder.AddTimeout(timeout: settings.Value.RegistrationTimeout).Build();
    }

    private static ValueTask<bool> ShouldRetry(RetryPredicateArguments<object> arguments)
    {
        bool isStopping = arguments.Context.CancellationToken.IsCancellationRequested;
        bool canRetry = arguments.Outcome.Exception is not null and not AgentHubRejectedException;

        return ValueTask.FromResult(result: canRetry && !isStopping);
    }

    private ValueTask OnRetryAsync(OnRetryArguments<object> arguments)
    {
        int attempt = arguments.AttemptNumber + 1;
        logger.ZLogWarning(
            exception: arguments.Outcome.Exception,
            message: $"Agent hub attempt {attempt} failed. Retrying in {arguments.RetryDelay}."
        );
        return ValueTask.CompletedTask;
    }
}
