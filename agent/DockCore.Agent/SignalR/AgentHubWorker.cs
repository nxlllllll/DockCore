using DockCore.Sdk.Sdui.Models;
using DockCore.Shared.Transport;
using Microsoft.AspNetCore.SignalR.Client;

namespace DockCore.Agent.SignalR;

internal sealed class AgentHubWorker(
    AgentConnectionFactory connections,
    NodeRegistrationFactory registrations,
    AgentRequestHandler<SduiScreenRequest> screens,
    AgentRequestHandler<SduiActionRequest> actions,
    AgentHubPolicies policies,
    ILogger<AgentHubWorker> logger
) : BackgroundService
{
    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using HubConnection connection = connections.Create();
        using IDisposable screenHandler = connection.On<SduiScreenRequest, AgentResponse>(
            methodName: AgentMethods.GetModuleScreen,
            handler: screens.HandleAsync
        );
        using IDisposable actionHandler = connection.On<SduiActionRequest, AgentResponse>(
            methodName: AgentMethods.ExecuteAction,
            handler: actions.HandleAsync
        );

        AgentHubSession session = new AgentHubSession(
            connection: connection,
            registrations: registrations,
            retry: policies.CreateRetry(),
            registrationTimeout: policies.CreateRegistrationTimeout(),
            logger: logger
        );
        await session.RunAsync(cancellationToken: stoppingToken);
    }
}
