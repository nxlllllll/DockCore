using DockCore.Agent.Modules.Handlers;
using DockCore.Sdk.Modules;
using DockCore.Sdk.Sdui.Models;
using DockCore.Shared.Pipelines;
using DockCore.Shared.Transport;
using DockCore.Shared.Transport.Errors;

namespace DockCore.Agent.Modules;

/// <summary>Регистрация встроенных модулей и обработчиков запросов агента.</summary>
public static class ModuleServiceCollectionExtensions
{
    /// <summary>Подключает реестр модулей и конвейеры обработки запросов агента.</summary>
    public static IServiceCollection AddDockCoreModules(this IServiceCollection services)
    {
        services.AddSingleton(implementationInstance: ModuleHostInfoFactory.Create());
        services.AddDockModule<CoreDiagnosticsModule>();
        services.AddModuleRegistry();
        services.AddSingleton<IValidator<IModuleRequest, NodeMismatchError>, NodeRequestValidator>();

        services.AddModulePipeline<SduiScreenRequest>(
            operation: AgentMethods.GetModuleScreen
        ).HandleWith<RenderScreenHandler>();

        services.AddModulePipeline<SduiActionRequest>(
            operation: AgentMethods.ExecuteAction
        ).HandleWith<ExecuteActionHandler>();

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
