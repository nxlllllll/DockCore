namespace DockCore.Sdk.Identifiers;

/// <summary>Идентификатор модуля из его манифеста.</summary>
public sealed record ModuleId(string Value) : StringIdentifier(value: Value);
