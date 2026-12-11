using DockCore.Sdk.Sdui.Actions;
using DockCore.Sdk.Sdui.Attributes;
using DockCore.Sdk.Sdui.Enums;
using DockCore.Sdk.Sdui.Models;

namespace DockCore.Sdk.Sdui.Nodes;

/// <summary>
/// Основная карточка поверхности Graphite Tonal с поддержкой тапа по всей области,
/// аватара со статус-точкой, бейджа, overflow-меню (<c>⋮</c>) и чипсов модулей.
/// </summary>
[SduiNode(typeName: "card")]
public sealed record CardNode : UiNode
{
    public required string Title { get; init; }

    public string? Subtitle { get; init; }

    public SduiIcon? Icon { get; init; }

    public SduiStatusDot? StatusDot { get; init; }

    public SduiBadge? Badge { get; init; }

    public SduiTone? Tone { get; init; }

    public SduiAction? Action { get; init; }

    public IReadOnlyList<SduiMenuItem>? Menu { get; init; }

    public IReadOnlyList<string>? Chips { get; init; }

    public IReadOnlyList<UiNode> Children { get; init; } = [];
}
