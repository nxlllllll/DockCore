using DockCore.Agent.Modules.Handlers;
using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Modules;
using DockCore.Shared.Transport.Methods;
using DockCore.Shared.Validation;

namespace DockCore.Agent.Modules;

/// <summary>Регистрация встроенных модулей и обработчиков запросов агента.</summary>
public static class ModuleServiceCollectionExtensions
{
    /// <summary>Подключает реестр модулей и конвейеры обработки запросов агента.</summary>
    public static IServiceCollection AddDockCoreModules(this IServiceCollection services)
    {
        services.AddSingleton(implementationFactory: static provider =>
            ModuleHostInfoFactory.Create(nodeId: provider.GetRequiredService<NodeId>())
        );
        services.AddDockModule<CoreDiagnosticsModule>();
        services.AddModuleRegistry();
        services.AddSingleton<IValidator<IModuleRequest>, NodeRequestValidator>();

        services.AddModulePipeline(method: GetModuleScreenMethod.Instance)
             .HandleWith<RenderScreenHandler>();

        services.AddModulePipeline(method: ExecuteActionMethod.Instance)
             .HandleWith<ExecuteActionHandler>();

        return services;
    }

    /// <summary>Регистрирует модуль в единственном экземпляре на весь срок работы агента.</summary>
    public static IServiceCollection AddDockModule<TModule>(
        this IServiceCollection services
    ) where TModule : class, IDockModule
        => services.AddSingleton<IDockModule, TModule>();

    private static void AddModuleRegistry(this IServiceCollection services)
    {
        services.AddLogging();
        services.AddSingleton<ModuleRegistry>();
        services.AddSingleton<IModuleRegistry>(implementationFactory: GetRegistry);
        services.AddHostedService<ModuleRegistry>(implementationFactory: GetRegistry);
    }

    private static ModuleRegistry GetRegistry(IServiceProvider provider)
        => provider.GetRequiredService<ModuleRegistry>();
}
