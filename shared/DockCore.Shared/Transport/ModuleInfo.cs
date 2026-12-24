using DockCore.Sdk.Modules.Models;
using DockCore.Sdk.Serialization;

namespace DockCore.Shared.Transport;

/// <summary>Сведения о модуле на управляемом узле.</summary>
[JsonMappedBy<ModuleInfoContract>]
public sealed record ModuleInfo
{
    /// <summary>Манифест модуля.</summary>
    public required ModuleManifest Manifest { get; init; }

    /// <summary>Состояние модуля на момент регистрации узла.</summary>
    public required ModuleState State { get; init; }
}
