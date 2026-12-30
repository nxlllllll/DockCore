using DockCore.Agent.Modules.Middleware;
using DockCore.Sdk.Modules;
using DockCore.Sdk.Modules.Results;
using DockCore.Shared.Pipelines;
using DockCore.Shared.Transport;
using DockCore.Shared.Transport.Methods;

namespace DockCore.Agent.Modules;

internal static class ModulePipelineExtensions
{
    /// <summary>Задаёт общий порядок проверки адреса, поиска модуля и обработки сбоев.</summary>
    public static PipelineBuilder<ModuleCall<TRequest>, ModuleActionResult> AddModulePipeline<TRequest>(
        this IServiceCollection services,
        ClientMethod<TRequest, AgentResponse> method
    ) where TRequest : IModuleRequest
    {
        services.AddSingleton(implementationInstance: method);

        return services.AddSingletonPipeline<TRequest, ModuleActionResult>()
            .Use<NodeValidationMiddleware<TRequest>>()
            .Transform<ModuleResolutionMiddleware<TRequest>, ModuleCall<TRequest>>()
            .Use<ModuleExceptionMiddleware<TRequest>>();
    }
}
