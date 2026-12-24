using DockCore.Shared.Transport;
using Microsoft.AspNetCore.SignalR;

namespace DockCore.Tests.Fixtures.SignalR;

/// <summary>Фиксирует регистрации агента на тестовом сервере.</summary>
internal sealed class TestAgentHub(AgentHubServer server) : Hub
{
    /// <summary>Обрывает транспорт до регистрации узла на этом соединении.</summary>
    public void AbortTransport()
    {
        var transport = Context.GetHttpContext() ?? throw new InvalidOperationException(message: "No HTTP connection.");
        transport.Abort();
    }

    /// <summary>Передаёт тесту запрос регистрации вместе с идентификатором соединения.</summary>
    public async Task RegisterNode(RegisterNodeRequest request)
    {
        AgentRegistration registration = new AgentRegistration(
            ConnectionId: Context.ConnectionId,
            Request: request,
            Transport: Context.GetHttpContext() ?? throw new InvalidOperationException(message: "No HTTP connection.")
        );
        await server.RegisterAsync(registration: registration, cancellationToken: Context.ConnectionAborted);
    }
}
