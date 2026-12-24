namespace DockCore.Sdk.Identifiers;

/// <summary>Идентификатор управляемого узла.</summary>
public sealed record NodeId(string Value) : StringIdentifier(value: Value);
