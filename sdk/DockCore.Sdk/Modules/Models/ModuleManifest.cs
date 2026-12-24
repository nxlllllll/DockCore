using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Modules.Enums;
using DockCore.Sdk.Sdui.Models;

namespace DockCore.Sdk.Modules.Models;

/// <summary>
/// Манифест модуля DockCore с метаданными для отображения на клиенте
/// и проверки совместимости при загрузке плагина.
/// </summary>
public sealed record ModuleManifest
{
    /// <summary>
    /// Уникальный идентификатор модуля в маршрутах (например, <c>core.diagnostics</c>).
    /// </summary>
    public required ModuleId Id { get; init; }

    /// <summary>Отображаемое название модуля в интерфейсе.</summary>
    public required string DisplayName { get; init; }

    /// <summary>Семантическая версия модуля.</summary>
    public required Version Version { get; init; }

    /// <summary>Краткое описание возможностей модуля.</summary>
    public string? Description { get; init; }

    /// <summary>Иконка модуля (удалённый SVG и локальный fallback).</summary>
    public SduiIcon? Icon { get; init; }

    /// <summary>Минимальная совместимая версия <c>DockCore.Sdk</c>.</summary>
    public Version MinSdkVersion { get; init; } = SduiContract.Version;

    /// <summary>Поддерживаемые операционные системы (по умолчанию все платформы).</summary>
    public ModulePlatforms SupportedPlatforms { get; init; } = ModulePlatforms.All;

    /// <summary>Проверяет, поддерживается ли указанная платформа данным модулем.</summary>
    public bool SupportsPlatform(ModulePlatforms platform)
        => platform != ModulePlatforms.None && SupportedPlatforms.HasFlag(flag: platform);
}
