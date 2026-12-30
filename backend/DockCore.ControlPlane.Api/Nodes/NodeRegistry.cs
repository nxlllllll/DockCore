using System.Collections.Concurrent;
using DockCore.ControlPlane.Api.Nodes.Models;
using DockCore.Sdk.Identifiers;

namespace DockCore.ControlPlane.Api.Nodes;

/// <summary>Индексирует узлы по идентификатору и сохраняет их при отключении.</summary>
internal sealed class NodeRegistry : INodeRegistry
{
    private readonly ConcurrentDictionary<NodeId, NodeEntry> _nodes = new ConcurrentDictionary<NodeId, NodeEntry>();

    /// <inheritdoc />
    public IReadOnlyCollection<RegisteredNode> Nodes
        => _nodes.Values.Select(selector: static entry => entry.Snapshot).ToArray();

    /// <inheritdoc />
    public RegisteredNode? Find(NodeId nodeId)
        => FindEntry(nodeId: nodeId)?.Snapshot;

    /// <inheritdoc />
    public void Register(RegisteredNode node)
    {
        if (!node.IsOnline)
            throw new ArgumentException(message: "Registration requires a connection.", paramName: nameof(node));

        NodeId nodeId = node.Id;
        if (_nodes.TryAdd(key: nodeId, value: new NodeEntry(node: node)))
            return;

        // Записи не удаляются. Все подключения узла обновляют один и тот же снимок.
        _nodes[nodeId].Register(node: node);
    }

    /// <inheritdoc />
    public bool Disconnect(
        NodeId nodeId,
        ConnectionId connectionId
    ) => FindEntry(nodeId: nodeId)?.Disconnect(connectionId: connectionId) ?? false;

    /// <inheritdoc />
    public bool RecordRoundTripTime(
        NodeId nodeId,
        RoundTripMeasurement measurement
    ) => FindEntry(nodeId: nodeId)?.RecordRoundTripTime(measurement: measurement) ?? false;

    private NodeEntry? FindEntry(NodeId nodeId)
        => _nodes.GetValueOrDefault(key: nodeId);
}
