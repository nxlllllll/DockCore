using DockCore.Sdk.Sdui.Attributes;

namespace DockCore.Sdk.Sdui.Actions;

/// <summary>Действие навигации на указанный маршрут SDUI-экрана.</summary>
[SduiAction(typeName: "navigate")]
public sealed record NavigateAction : SduiAction
{
    public required string Route { get; init; }
}
