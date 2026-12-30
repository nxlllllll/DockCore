using DockCore.ControlPlane.Api.Nodes;
using DockCore.ControlPlane.Api.Nodes.Models;
using DockCore.Sdk.Identifiers;
using DockCore.Shared.Errors;
using DockCore.Shared.Pipelines;
using DockCore.Shared.Results;
using Microsoft.AspNetCore.SignalR;

namespace DockCore.ControlPlane.Api.Hubs.Agents.Pipeline;

/// <summary>
/// Проверяет наличие узла, его текущее подключение и получает прокси клиента SignalR.
/// </summary>
internal sealed class NodeResolutionMiddleware(
    IHubContext<AgentHub> hub,
    INodeRegistry registry
) : IPipelineMiddleware<AgentCallRequest, ResolvedAgentCall, AgentCallResult>
{
    /// <inheritdoc />
    public async Task<AgentCallResult> InvokeAsync(
        AgentCallRequest input,
        IRequestHandler<ResolvedAgentCall, AgentCallResult> next,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        NodeId nodeId = input.NodeId;
        RegisteredNode? node = registry.Find(nodeId: nodeId);
        if (node is null)
            return new NodeNotFoundError { NodeId = nodeId };

        if (node.Connection is not { } connection)
            return new NodeOfflineError { NodeId = nodeId };

        ISingleClientProxy client = hub.Clients.Client(connectionId: connection.Id.Value);
        ResolvedAgentCall call = new ResolvedAgentCall(
            Request: input,
            Connection: connection,
            Client: client
        );
        return await next.HandleAsync(input: call, cancellationToken: cancellationToken);
    }
}
