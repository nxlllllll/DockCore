using DockCore.Sdk.Sdui.Attributes;
using DockCore.Sdk.Sdui.Enums;

namespace DockCore.Sdk.Sdui.Nodes;

/// <summary>Текстовый примитив с ролью типографики и семантическим тоном.</summary>
[SduiNode(typeName: "text")]
public sealed record TextNode : UiNode
{
    public required string Value { get; init; }

    public SduiTextStyle? Style { get; init; }

    public SduiTone? Tone { get; init; }
}
