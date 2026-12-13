using System.Runtime.InteropServices;
using DockCore.Sdk.Modules.Enums;

namespace DockCore.Sdk.Modules.Models;

/// <summary>Сведения об операционной системе и среде выполнения узла.</summary>
public sealed record OperatingSystemInfo
{
    /// <summary>Операционная система узла в виде флага платформы.</summary>
    public required ModulePlatforms Platform { get; init; }

    /// <summary>Отображаемое название ОС узла (например, <c>Windows 11 Pro</c>).</summary>
    public required string Name { get; init; }

    /// <summary>Версия ОС или ядра (например, <c>10.0.26100.0</c> или <c>6.8.0.0</c>).</summary>
    public required Version Version { get; init; }

    /// <summary>Архитектура процессора хоста (например, <c>X64</c> или <c>Arm64</c>).</summary>
    public required Architecture CpuArchitecture { get; init; }

    /// <summary>Признак запуска агента с повышенными привилегиями (<c>root</c> / Administrator).</summary>
    public bool IsElevated { get; init; }
}
