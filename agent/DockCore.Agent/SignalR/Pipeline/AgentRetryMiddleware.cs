using DockCore.Shared.Pipelines;
using DockCore.Shared.Results;
using Polly;

namespace DockCore.Agent.SignalR.Pipeline;

/// <summary>Повторяет подключение и регистрацию узла при временных сбоях.</summary>
internal sealed class AgentRetryMiddleware(
    AgentHubPolicies policies
) : IPipelineMiddleware<AgentHubConnection, RegisterNodeResult>
{
    private readonly ResiliencePipeline _retry = policies.CreateRetry();

    /// <inheritdoc />
    public async Task<RegisterNodeResult> InvokeAsync(
        AgentHubConnection input,
        IRequestHandler<AgentHubConnection, RegisterNodeResult> next,
        CancellationToken cancellationToken
    ) => await _retry.ExecuteAsync(
        callback: async token => await next.HandleAsync(input: input, cancellationToken: token),
        cancellationToken: cancellationToken
    );
}
