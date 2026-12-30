using DockCore.Shared.Pipelines;
using DockCore.Shared.Results;

namespace DockCore.Agent.SignalR.Pipeline;

/// <summary>Регистрация конвейера подключения и регистрации агента.</summary>
internal static class AgentSessionPipelineExtensions
{
    /// <summary>Подключает конвейер повторов, обработки отказов, соединения и регистрации узла.</summary>
    public static IServiceCollection AddAgentSessionPipeline(this IServiceCollection services)
        => services.AddSingletonPipeline<AgentHubConnection, RegisterNodeResult>()
            .Use<AgentRetryMiddleware>()
            .Use<AgentRejectionMiddleware>()
            .Use<AgentConnectionMiddleware>()
            .Use<AgentRegistrationTimeoutMiddleware>()
            .HandleWith<RegisterNodeHandler>();
}
