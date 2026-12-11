using DockCore.Sdk.Sdui.Actions;
using DockCore.Sdk.Sdui.Attributes;
using DockCore.Sdk.Sdui.Enums;
using DockCore.Sdk.Sdui.Models;

namespace DockCore.Sdk.Sdui.Nodes;

/// <summary>
/// Компактная строка списка внутри карточки
/// (контейнеры Docker, модули, процессы).
/// </summary>
[SduiNode(typeName: "list_row")]
public sealed record ListRowNode : UiNode
{
    public required string Title { get; init; }

    public string? Subtitle { get; init; }

    public SduiStatusDot? StatusDot { get; init; }

    public string? StatusLabel { get; init; }

    public string? TrailingText { get; init; }

    public SduiAction? Action { get; init; }

    public IReadOnlyList<SduiMenuItem>? Menu { get; init; }
}
