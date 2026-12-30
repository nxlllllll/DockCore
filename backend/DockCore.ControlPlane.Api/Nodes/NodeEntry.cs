using System.Collections.Immutable;
using DockCore.ControlPlane.Api.Nodes.Models;

namespace DockCore.ControlPlane.Api.Nodes;

/// <summary>Атомарно обновляет снимок одного узла при смене подключения и получении ответа.</summary>
internal sealed class NodeEntry(RegisteredNode node)
{
    private RegisteredNode _snapshot = node;

    /// <summary>Текущий снимок узла.</summary>
    public RegisteredNode Snapshot
        => Volatile.Read(location: ref _snapshot);

    /// <summary>Публикует сведения о новом подключении.</summary>
    public void Register(RegisteredNode node)
        => Interlocked.Exchange(location1: ref _snapshot, value: node);

    /// <summary>Игнорирует запоздалое отключение предыдущего соединения.</summary>
    public bool Disconnect(
        ConnectionId connectionId
    ) => ImmutableInterlocked.Update(
        location: ref _snapshot,
        transformer: DisconnectNode,
        transformerArgument: connectionId
    );

    /// <summary>Записывает время ответа агента для текущего подключения.</summary>
    public bool RecordRoundTripTime(
        RoundTripMeasurement measurement
    ) => ImmutableInterlocked.Update(
        location: ref _snapshot,
        transformer: UpdateRoundTripTime,
        transformerArgument: measurement
    );

    private static RegisteredNode DisconnectNode(
        RegisteredNode current,
        ConnectionId connectionId)
    {
        if (current.Connection?.Id != connectionId)
            return current;

        return current with { Connection = null };
    }

    private static RegisteredNode UpdateRoundTripTime(
        RegisteredNode current,
        RoundTripMeasurement measurement)
    {
        NodeConnection? connection = current.Connection;
        if (connection is null || connection.Id != measurement.ConnectionId)
            return current;

        return current with
        {
            Connection = connection with { LastRoundTripTime = measurement.Elapsed },
        };
    }
}
