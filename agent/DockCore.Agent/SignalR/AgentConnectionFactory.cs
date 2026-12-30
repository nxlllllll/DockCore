using DockCore.Agent.Authentication;
using DockCore.Shared;
using Microsoft.AspNetCore.Http.Connections.Client;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Options;

namespace DockCore.Agent.SignalR;

internal sealed class AgentConnectionFactory(
    IOptions<AgentHubOptions> settings,
    INodeCredentialsProvider credentials,
    IEnumerable<IConfigureOptions<HttpConnectionOptions>> transportOptions,
    IEnumerable<IAgentConnectionBinding> bindings)
{
    /// <summary>Создаёт обёртку SignalR-соединения с привязанными обработчиками методов.</summary>
    public AgentHubConnection Create()
    {
        HubConnectionBuilder builder = new HubConnectionBuilder();
        builder.WithUrl(url: settings.Value.Url, configureHttpConnection:
            options => options.AccessTokenProvider = credentials.GetAccessTokenAsync
        );
        foreach (IConfigureOptions<HttpConnectionOptions> options in transportOptions)
            builder.Services.AddSingleton(implementationInstance: options);

        builder.AddJsonProtocol(configure: static options =>
            options.PayloadSerializerOptions.AddDockCoreJsonContracts()
        );
        AgentHubConnection connection = new AgentHubConnection(connection: builder.Build());
        foreach (IAgentConnectionBinding binding in bindings)
            binding.Bind(connection: connection);

        return connection;
    }
}
