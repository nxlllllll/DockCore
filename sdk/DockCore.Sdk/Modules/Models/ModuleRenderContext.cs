using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Modules.Routing;

namespace DockCore.Sdk.Modules.Models;

/// <summary>Контекст запроса на отрисовку SDUI-экрана модуля.</summary>
public sealed record ModuleRenderContext
{
    /// <summary>Идентификатор узла, для которого запрашивается экран.</summary>
    public required NodeId NodeId { get; init; }

    /// <summary>Целевой маршрут экрана внутри модуля (главный или вложенный).</summary>
    public ModuleRoute Route { get; init; } = ModuleRoute.Main;
}
