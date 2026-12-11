using DockCore.Sdk.Sdui.Enums;

namespace DockCore.Sdk.Sdui.Models;

/// <summary>
/// Конфигурация диалога подтверждения перед выполнением
/// рискованного или опасного действия.
/// </summary>
public sealed record SduiConfirmation
{
    public required string Title { get; init; }

    public string? Subtitle { get; init; }

    public required string Message { get; init; }

    public SduiTone Tone { get; init; } = SduiTone.Warn;

    public IReadOnlyList<SduiSummaryItem>? Summary { get; init; }

    public string? RequireInput { get; init; }

    public string? InputHint { get; init; }

    public required string ConfirmLabel { get; init; }

    public required string CancelLabel { get; init; }
}
