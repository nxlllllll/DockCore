using DockCore.Sdk.Sdui.Attributes;
using DockCore.Sdk.Sdui.Enums;

namespace DockCore.Sdk.Sdui.Nodes;

/// <summary>Отдельная нода статусного бейджа (пилюли).</summary>
[SduiNode(typeName: "badge")]
public sealed record BadgeNode : UiNode
{
    public required string Label { get; init; }

    public SduiTone? Tone { get; init; }

    public bool? ShowDot { get; init; }
}
