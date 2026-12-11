namespace DockCore.Sdk.Sdui.Models;

/// <summary>
/// Пара «ключ — значение» внутри блока сводки
/// в диалоге <see cref="SduiConfirmation"/>.
/// </summary>
public sealed record SduiSummaryItem
{
    public required string Label { get; init; }

    public required string Value { get; init; }
}
