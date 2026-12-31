using DockCore.ControlPlane.Api.Hubs.Agents.Pipeline;
using DockCore.Shared.Pipelines;
using DockCore.Shared.Results;

namespace DockCore.Tests.Fixtures.Hubs;

/// <summary>Заглушка звена конвейера, удерживающая вызов до внешнего сигнала или отмены.</summary>
internal sealed class DeferredAgentCallHandler(TaskCompletionSource<AgentCallResult> completion)
    : IRequestHandler<ResolvedAgentCall, AgentCallResult>
{
    /// <inheritdoc />
    public async Task<AgentCallResult> HandleAsync(
        ResolvedAgentCall input,
        CancellationToken cancellationToken)
        => await completion.Task.WaitAsync(cancellationToken: cancellationToken);
}
