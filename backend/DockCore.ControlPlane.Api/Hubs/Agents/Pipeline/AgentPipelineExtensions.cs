using DockCore.Shared.Pipelines;
using DockCore.Shared.Results;

namespace DockCore.ControlPlane.Api.Hubs.Agents.Pipeline;

/// <summary>Регистрация единого исходящего конвейера вызовов к агенту.</summary>
internal static class AgentPipelineExtensions
{
    /// <summary>Подключает общую цепочку обработки исходящих вызовов к агенту.</summary>
    public static IServiceCollection AddAgentPipeline(this IServiceCollection services)
        => services.AddSingletonPipeline<AgentCallRequest, AgentCallResult>()
            .Transform<NodeResolutionMiddleware, ResolvedAgentCall>()
            .Use<AgentCallExceptionMiddleware>()
            .Use<AgentCallTimeoutMiddleware>()
            .Use<AgentRoundTripMiddleware>()
            .HandleWith<AgentInvocationHandler>();
}
