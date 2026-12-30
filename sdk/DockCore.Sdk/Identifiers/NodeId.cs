namespace DockCore.Sdk.Identifiers;

/// <summary>Идентификатор управляемого узла.</summary>
public sealed record NodeId(Guid Value)
    : GuidIdentifier<NodeId>(value: Value), IIdentifier<NodeId, Guid>
{
    static NodeId IIdentifier<NodeId, Guid>.Create(Guid value)
        => new NodeId(Value: value);
}
