using DockCore.ControlPlane.Api.Nodes.Models;
using DockCore.Sdk.Identifiers;

namespace DockCore.ControlPlane.Api.Hubs.Agents;

/// <summary>Идентификаторы и состояние регистрации одного подключения агента.</summary>
internal sealed class AgentConnectionFeature(NodeId nodeId, ConnectionId connectionId)
{
    /// <summary>Узел, которому выдан токен.</summary>
    public NodeId NodeId { get; } = nodeId;

    /// <summary>Идентификатор текущего подключения SignalR.</summary>
    public ConnectionId ConnectionId { get; } = connectionId;

    /// <summary>Узел уже зарегистрировался на этом соединении.</summary>
    public bool IsRegistered { get; private set; }

    /// <summary>Отмечает успешную запись узла в реестр.</summary>
    public void MarkRegistered()
        => IsRegistered = true;
}
