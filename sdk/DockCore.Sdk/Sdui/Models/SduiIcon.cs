namespace DockCore.Sdk.Sdui.Models;

/// <summary>
/// Дескриптор удалённой иконки (SVG в Yandex Object Storage)
/// с локальным fallback-ключом.
/// </summary>
public sealed record SduiIcon
{
    public Uri? Url { get; init; }

    public required string Fallback { get; init; }

    public bool Tintable { get; init; } = true;
}
