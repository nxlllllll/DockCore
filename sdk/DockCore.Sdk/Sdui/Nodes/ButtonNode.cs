using DockCore.Sdk.Sdui.Actions;
using DockCore.Sdk.Sdui.Attributes;
using DockCore.Sdk.Sdui.Enums;
using DockCore.Sdk.Sdui.Models;

namespace DockCore.Sdk.Sdui.Nodes;

/// <summary>Интерактивная кнопка действия.</summary>
[SduiNode(typeName: "button")]
public sealed record ButtonNode : UiNode
{
    public required string Label { get; init; }

    public SduiIcon? Icon { get; init; }

    public SduiButtonVariant Variant { get; init; } = SduiButtonVariant.Primary;

    public required SduiAction Action { get; init; }
}
