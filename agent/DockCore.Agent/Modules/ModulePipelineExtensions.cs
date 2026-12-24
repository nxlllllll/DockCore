using DockCore.Agent.Modules.Middleware;
using DockCore.Sdk.Modules;
using DockCore.Sdk.Modules.Results;
using DockCore.Shared.Pipelines;

namespace DockCore.Agent.Modules;

internal static class ModulePipelineExtensions
{
    /// <summary>Задаёт общий порядок проверки адреса, поиска модуля и обработки сбоев.</summary>
    public static PipelineBuilder<ModuleCall<TRequest>, ModuleActionResult> AddModulePipeline<TRequest>(
        this IServiceCollection services,
        string operation
    ) where TRequest : IModuleRequest
    {
        services.AddSingleton(implementationInstance: new ModuleOperation<TRequest>(Name: operation));

        return services.AddSingletonPipeline<TRequest, ModuleActionResult>()
            .Use<NodeValidationMiddleware<TRequest>>()
            .Transform<ModuleResolutionMiddleware<TRequest>, ModuleCall<TRequest>>()
            .Use<ModuleExceptionMiddleware<TRequest>>();
    }
}
