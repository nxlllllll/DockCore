using DockCore.Sdk.Identifiers;

namespace DockCore.Sdk.Modules.Models;

/// <summary>Информация об узле, ОС и агенте, передаваемая модулю при инициализации.</summary>
public sealed record ModuleHostInfo
{
    /// <summary>Уникальный идентификатор узла в системе DockCore.</summary>
    public required NodeId NodeId { get; init; }

    /// <summary>Сетевое имя машины (hostname).</summary>
    public required string HostName { get; init; }

    /// <summary>Сведения об операционной системе и правах запуска агента.</summary>
    public required OperatingSystemInfo OperatingSystem { get; init; }

    /// <summary>Версия запущенного агента <c>DockCore.Agent</c>.</summary>
    public required Version AgentVersion { get; init; }
}
