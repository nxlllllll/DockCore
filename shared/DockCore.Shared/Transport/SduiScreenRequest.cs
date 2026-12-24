using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Modules;
using DockCore.Sdk.Modules.Routing;

namespace DockCore.Shared.Transport;

/// <summary>Запрос экрана модуля на конкретном узле.</summary>
public sealed record SduiScreenRequest : IModuleRequest
{
    /// <summary>Идентификатор целевого узла.</summary>
    public required NodeId NodeId { get; init; }

    /// <summary>Идентификатор модуля на узле.</summary>
    public required ModuleId ModuleId { get; init; }

    /// <summary>Маршрут внутри модуля. По умолчанию открывается главный экран.</summary>
    public ModuleRoute Route { get; init; } = ModuleRoute.Main;
}
