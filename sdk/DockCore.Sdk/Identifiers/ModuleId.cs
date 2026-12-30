namespace DockCore.Sdk.Identifiers;

/// <summary>Идентификатор модуля из его манифеста.</summary>
public sealed record ModuleId(string Value)
    : StringIdentifier<ModuleId>(value: Value), IIdentifier<ModuleId, string>
{
    static ModuleId IIdentifier<ModuleId, string>.Create(string value)
        => new ModuleId(Value: value);
}
