namespace DockCore.Sdk.Modules.Routing;

/// <summary>Маршрут главного (корневого) экрана модуля.</summary>
public sealed class MainModuleRoute : ModuleRoute
{
    internal MainModuleRoute(IReadOnlyDictionary<string, string> query)
        : base(query: query) { }
}
