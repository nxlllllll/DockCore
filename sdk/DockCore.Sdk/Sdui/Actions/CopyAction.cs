using DockCore.Sdk.Sdui.Attributes;

namespace DockCore.Sdk.Sdui.Actions;

/// <summary>
/// Локальное клиентское действие копирования строки
/// в буфер обмена.
/// </summary>
[SduiAction(typeName: "copy")]
public sealed record CopyAction : SduiAction
{
    public required string Value { get; init; }

    public string? Toast { get; init; }
}
