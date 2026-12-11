using DockCore.Sdk.Sdui.Enums;

namespace DockCore.Sdk.Sdui.Models;

/// <summary>
/// Компактный статусный бейдж,
/// отображаемый в шапке экрана или карточки.
/// </summary>
public sealed record SduiBadge
{
    public required string Label { get; init; }

    public SduiTone Tone { get; init; } = SduiTone.Neutral;

    public bool ShowDot { get; init; }
}
