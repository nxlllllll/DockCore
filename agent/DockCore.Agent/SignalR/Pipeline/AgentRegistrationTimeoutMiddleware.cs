using DockCore.Shared.Pipelines;
using DockCore.Shared.Results;
using Polly;

namespace DockCore.Agent.SignalR.Pipeline;

/// <summary>Ограничивает время ожидания ответа на регистрацию узла.</summary>
internal sealed class AgentRegistrationTimeoutMiddleware(
    AgentHubPolicies policies
) : IPipelineMiddleware<AgentHubConnection, RegisterNodeResult>
{
    private readonly ResiliencePipeline _timeout = policies.CreateRegistrationTimeout();

    /// <inheritdoc />
    public async Task<RegisterNodeResult> InvokeAsync(
        AgentHubConnection input,
        IRequestHandler<AgentHubConnection, RegisterNodeResult> next,
        CancellationToken cancellationToken
    ) => await _timeout.ExecuteAsync(
        callback: async token => await next.HandleAsync(input: input, cancellationToken: token),
        cancellationToken: cancellationToken
    );
}
