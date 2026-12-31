using DockCore.ControlPlane.Api.Hubs.Agents.Pipeline;
using DockCore.Shared.Pipelines;
using DockCore.Shared.Results;
using Microsoft.Extensions.Time.Testing;

namespace DockCore.Tests.Fixtures.Hubs;

/// <summary>Заглушка звена конвейера, сдвигающая тестовые часы перед возвратом готового результата.</summary>
internal sealed class AdvancingAgentCallHandler(
    FakeTimeProvider clock,
    TimeSpan advanceBy,
    AgentCallResult result
) : IRequestHandler<ResolvedAgentCall, AgentCallResult>
{
    /// <inheritdoc />
    public Task<AgentCallResult> HandleAsync(
        ResolvedAgentCall input,
        CancellationToken cancellationToken)
    {
        clock.Advance(delta: advanceBy);
        return Task.FromResult(result: result);
    }
}
