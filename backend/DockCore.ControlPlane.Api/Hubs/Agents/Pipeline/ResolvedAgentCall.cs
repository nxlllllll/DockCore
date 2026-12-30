using DockCore.ControlPlane.Api.Nodes.Models;
using DockCore.Sdk.Identifiers;
using Microsoft.AspNetCore.SignalR;

namespace DockCore.ControlPlane.Api.Hubs.Agents.Pipeline;

/// <summary>Исходящий запрос, привязанный к текущему подключению узла.</summary>
internal sealed record ResolvedAgentCall(
    AgentCallRequest Request,
    NodeConnection Connection,
    ISingleClientProxy Client)
{
    /// <summary>Идентификатор целевого узла.</summary>
    public NodeId NodeId => Request.NodeId;
}
