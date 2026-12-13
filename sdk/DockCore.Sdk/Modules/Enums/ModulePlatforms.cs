namespace DockCore.Sdk.Modules.Enums;

/// <summary>Поддерживаемые операционные системы для модуля DockCore.</summary>
[Flags]
public enum ModulePlatforms
{
    /// <summary>Платформы не указаны.</summary>
    None = 0,

    /// <summary>Операционная система Windows.</summary>
    Windows = 0x01,

    /// <summary>Операционная система Linux.</summary>
    Linux = 0x02,

    /// <summary>Операционная система macOS.</summary>
    MacOs = 0x04,

    /// <summary>Все поддерживаемые платформы (кроссплатформенный модуль).</summary>
    All = Windows | Linux | MacOs,
}
