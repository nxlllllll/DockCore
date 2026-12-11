using DockCore.Sdk.Sdui.Attributes;
using DockCore.Sdk.Sdui.Enums;

namespace DockCore.Sdk.Sdui.Nodes;

/// <summary>
/// Подписанная горизонтальная шкала загрузки ресурса
/// (<c>0..100%</c>, например CPU, RAM или диск).
/// </summary>
[SduiNode(typeName: "metric_bar")]
public sealed record MetricBarNode : UiNode
{
    public required string Label { get; init; }

    public required string ValueText { get; init; }

    public int Percent { get; init; }

    public SduiTone? Tone { get; init; }
}
