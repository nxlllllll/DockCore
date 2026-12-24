using DockCore.Sdk.Serialization;

namespace DockCore.Sdk.Modules.Routing;

/// <summary>Описывает маршрут экрана через относительный путь и параметры запроса.</summary>
internal sealed partial class ModuleRouteContract : JsonContract<ModuleRoute>
{
    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    protected override JsonDefinition Configure(JsonBuilder builder)
    {
        return builder.Optional<SubModuleRoute, string>(property: static route => route.SubPath)
            .Optional(property: static route => route.Query, ignoreEmpty: true)
            .Create<Fields>(factory: static fields => ModuleRoute.Parse(
                subPath: fields.SubPath,
                query: fields.Query
            ));
    }
}
