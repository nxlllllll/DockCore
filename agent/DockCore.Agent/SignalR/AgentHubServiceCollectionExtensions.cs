using DockCore.Agent.SignalR.Pipeline;
using DockCore.Sdk.Modules;
using DockCore.Shared.Transport;
using DockCore.Shared.Transport.Methods;
using Microsoft.Extensions.Options;

namespace DockCore.Agent.SignalR;

/// <summary>Регистрация клиента SignalR для связи с Control Plane.</summary>
public static class AgentHubServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        /// <summary>Подключает клиент хаба после регистрации модулей агента.</summary>
        public IServiceCollection AddAgentSignalR(IConfiguration configuration)
        {
            services.AddSingleton<IValidateOptions<AgentHubOptions>, AgentHubOptionsValidator>();

            services.AddOptions<AgentHubOptions>()
                 .Bind(config: configuration.GetSection(key: AgentHubOptions.SectionName))
                 .ValidateOnStart();

            services.AddSingleton<AgentConnectionFactory>();
            services.AddSingleton<AgentHubPolicies>();
            services.AddSingleton<NodeRegistrationFactory>();
            services.AddAgentMethodBinding(method: GetModuleScreenMethod.Instance);
            services.AddAgentMethodBinding(method: ExecuteActionMethod.Instance);
            services.AddAgentSessionPipeline();
            services.AddHostedService<AgentHubWorker>();
            return services;
        }

        private IServiceCollection AddAgentMethodBinding<TRequest>(
            ClientMethod<TRequest, AgentResponse> method
        ) where TRequest : IModuleRequest
        {
            _ = method;
            services.AddSingleton<AgentRequestHandler<TRequest>>();
            services.AddSingleton<IAgentConnectionBinding, AgentConnectionBinding<TRequest>>();
            return services;
        }
    }
}
