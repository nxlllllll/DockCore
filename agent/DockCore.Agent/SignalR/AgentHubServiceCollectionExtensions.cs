using DockCore.Sdk.Sdui.Models;
using DockCore.Shared.Transport;
using Microsoft.Extensions.Options;

namespace DockCore.Agent.SignalR;

/// <summary>Регистрация клиента SignalR для связи с Control Plane.</summary>
public static class AgentHubServiceCollectionExtensions
{
    /// <summary>Подключает клиент хаба после регистрации модулей агента.</summary>
    public static IServiceCollection AddAgentSignalR(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSingleton<IValidateOptions<AgentHubOptions>, AgentHubOptionsValidator>();

        services.AddOptions<AgentHubOptions>()
            .Bind(config: configuration.GetSection(key: AgentHubOptions.SectionName))
            .ValidateOnStart();

        services.AddSingleton<AgentConnectionFactory>();
        services.AddSingleton<AgentHubPolicies>();
        services.AddSingleton<NodeRegistrationFactory>();
        services.AddSingleton<AgentRequestHandler<SduiScreenRequest>>();
        services.AddSingleton<AgentRequestHandler<SduiActionRequest>>();
        services.AddHostedService<AgentHubWorker>();
        return services;
    }
}
