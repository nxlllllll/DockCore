using DockCore.Sdk.Sdui.Actions;
using DockCore.Sdk.Sdui.Enums;

namespace DockCore.Sdk.Sdui.Models;

/// <summary>
/// Пункт выпадающего overflow-меню (<c>⋮</c>)
/// на экране, карточке или строке списка.
/// </summary>
public sealed record SduiMenuItem
{
    public required string Label { get; init; }

    public SduiIcon? Icon { get; init; }

    public SduiMenuTone Tone { get; init; } = SduiMenuTone.Neutral;

    public required SduiAction Action { get; init; }
}
