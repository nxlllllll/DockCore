using DockCore.Sdk.Identifiers;

namespace DockCore.ControlPlane.Api.Nodes.Models;

/// <summary>Идентификатор подключения агента к SignalR-хабу.</summary>
internal sealed record ConnectionId(string Value)
    : StringIdentifier<ConnectionId>(value: Value), IIdentifier<ConnectionId, string>
{
    static ConnectionId IIdentifier<ConnectionId, string>.Create(string value)
        => new ConnectionId(Value: value);
}
