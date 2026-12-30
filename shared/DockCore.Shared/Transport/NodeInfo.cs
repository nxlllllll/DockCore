using DockCore.Sdk.Modules.Enums;

namespace DockCore.Shared.Transport;

/// <summary>Сведения об узле, которые агент передаёт при регистрации.</summary>
public sealed record NodeInfo
{
    /// <summary>Сетевое имя машины в исходном регистре.</summary>
    public required string HostName { get; init; }

    /// <summary>Платформа узла или <see cref="ModulePlatforms.None"/> для неизвестной ОС.</summary>
    public required ModulePlatforms Platform { get; init; }

    /// <summary>Версия запущенного агента.</summary>
    public required Version AgentVersion { get; init; }

    /// <summary>Версия SDK, загруженного агентом.</summary>
    public required Version SdkVersion { get; init; }
}
