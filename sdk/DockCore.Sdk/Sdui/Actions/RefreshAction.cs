using DockCore.Sdk.Sdui.Attributes;

namespace DockCore.Sdk.Sdui.Actions;

/// <summary>
/// Локальное клиентское действие перезагрузки
/// текущего SDUI-экрана на месте.
/// </summary>
[SduiAction(typeName: "refresh")]
public sealed record RefreshAction : SduiAction;
