using DockCore.ControlPlane.Api.Hubs.Agents.Pipeline;
using DockCore.Shared.Pipelines;
using DockCore.Shared.Results;

namespace DockCore.Tests.Fixtures.Hubs;

/// <summary>Заглушка звена конвейера вызовов агента, завершающаяся заданным исключением.</summary>
internal sealed class ThrowingAgentCallHandler(Exception error)
    : IRequestHandler<ResolvedAgentCall, AgentCallResult>
{
    /// <inheritdoc />
    public Task<AgentCallResult> HandleAsync(
        ResolvedAgentCall input,
        CancellationToken cancellationToken)
        => Task.FromException<AgentCallResult>(exception: error);
}
