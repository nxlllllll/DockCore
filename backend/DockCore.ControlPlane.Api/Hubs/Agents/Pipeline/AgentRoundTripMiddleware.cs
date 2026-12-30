using DockCore.ControlPlane.Api.Nodes;
using DockCore.ControlPlane.Api.Nodes.Models;
using DockCore.Shared.Errors;
using DockCore.Shared.Pipelines;
using DockCore.Shared.Results;

namespace DockCore.ControlPlane.Api.Hubs.Agents.Pipeline;

/// <summary>Измеряет RTT валидного ответа агента и проверяет актуальность подключения.</summary>
internal sealed class AgentRoundTripMiddleware(
    INodeRegistry registry,
    TimeProvider timeProvider
) : IPipelineMiddleware<ResolvedAgentCall, AgentCallResult>
{
    /// <inheritdoc />
    public async Task<AgentCallResult> InvokeAsync(
        ResolvedAgentCall input,
        IRequestHandler<ResolvedAgentCall, AgentCallResult> next,
        CancellationToken cancellationToken)
    {
        long start = timeProvider.GetTimestamp();
        AgentCallResult result = await next.HandleAsync(input: input, cancellationToken: cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        RoundTripMeasurement measurement = new RoundTripMeasurement(
            ConnectionId: input.Connection.Id,
            Elapsed: timeProvider.GetElapsedTime(startingTimestamp: start)
        );
        if (!registry.RecordRoundTripTime(nodeId: input.NodeId, measurement: measurement))
            return new AgentConnectionLostError { NodeId = input.NodeId };

        return result;
    }
}
