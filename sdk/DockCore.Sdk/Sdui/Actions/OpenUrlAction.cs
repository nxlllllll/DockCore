using DockCore.Sdk.Sdui.Attributes;

namespace DockCore.Sdk.Sdui.Actions;

/// <summary>
/// Клиентское действие открытия внешней ссылки
/// в системном браузере.
/// </summary>
[SduiAction(typeName: "open_url")]
public sealed record OpenUrlAction : SduiAction
{
    public required Uri Url { get; init; }
}
