using DockCore.Shared;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Options;

namespace DockCore.Agent.SignalR;

internal sealed class AgentConnectionFactory(IOptions<AgentHubOptions> settings)
{
    /// <summary>Создаёт соединение с транспортными контрактами DockCore.</summary>
    public HubConnection Create()
    {
        HubConnectionBuilder builder = new HubConnectionBuilder();
        builder.WithUrl(url: settings.Value.Url).WithAutomaticReconnect();
        builder.AddJsonProtocol(configure: static options =>
            options.PayloadSerializerOptions.AddDockCoreJsonContracts()
        );
        return builder.Build();
    }
}
