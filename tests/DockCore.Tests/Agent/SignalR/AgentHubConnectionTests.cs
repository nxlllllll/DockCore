using DockCore.Agent.Authentication;
using DockCore.Agent.Modules;
using DockCore.Agent.SignalR;
using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Modules.Models;
using DockCore.Sdk.Modules.Results;
using DockCore.Sdk.Results;
using DockCore.Sdk.Sdui.Models;
using DockCore.Sdk.Sdui.Nodes;
using DockCore.Shared.Authentication;
using DockCore.Shared.Results;
using DockCore.Shared.Transport;
using DockCore.Shared.Transport.Methods;
using DockCore.Tests.Fixtures.Common;
using DockCore.Tests.Fixtures.SignalR;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace DockCore.Tests.Agent.SignalR;

/// <summary>Проверяет обёртку подключения агента: подписки, вызовы и ожидание разрыва.</summary>
public sealed class AgentHubConnectionTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(seconds: 15);

    /// <summary>Обёртка регистрирует узел, обслуживает подписки и завершает ожидание при обрыве связи.</summary>
    [Test]
    public async Task ConnectionWrapper_ShouldBindHandlersAndSignalClose()
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: Timeout);
        CancellationToken token = timeout.Token;
        await using AgentHubServer server = new AgentHubServer();
        await server.StartAsync(cancellationToken: token);

        AgentHubOptions options = new AgentHubOptions { Url = new Uri(uriString: server.HubUrl) };
        IConfiguration configuration = new ConfigurationManager { ["AgentHub:Token"] = TestNode.Token };
        AgentConnectionFactory factory = new AgentConnectionFactory(
            settings: Options.Create(options: options),
            credentials: new ConfigurationNodeCredentialsProvider(
                configuration: configuration,
                reader: new NodeTokenV1Provider()
            ),
            transportOptions: [server.Tls],
            bindings: []
        );

        await using AgentHubConnection connection = factory.Create();
        SduiScreen expectedScreen = new SduiScreen
        {
            ScreenId = "test.screen",
            Title = "Test",
            Root = new TextNode { Value = "ok" },
        };
        connection.On(
            method: GetModuleScreenMethod.Instance,
            handler: _ => Task.FromResult(result: new AgentResponse(
                result: ModuleActionResult.Success(screen: expectedScreen)
            ))
        );

        await connection.ConnectAsync(cancellationToken: token);
        ModuleHostInfo host = ModuleHostInfoFactory.Create(nodeId: TestNode.Home);
        ModuleRegistry registry = new ModuleRegistry(
            host: host,
            modules: [],
            logger: NullLogger<ModuleRegistry>.Instance
        );
        await registry.StartAsync(cancellationToken: token);
        RegisterNodeRequest request = new NodeRegistrationFactory(host: host, registry: registry).Create();

        RegisterNodeResult registration = await connection.InvokeAsync(
            method: RegisterNodeMethod.Instance,
            request: request,
            cancellationToken: token
        );
        await Assert.That(value: registration.IsSuccess).IsTrue();

        AgentRegistration received = await server.ReceiveAsync(cancellationToken: token);
        await Assert.That(value: received.ConnectionId).IsEqualTo(expected: connection.ConnectionId);

        AgentResponse response = await server.Client(connectionId: received.ConnectionId).InvokeAsync<AgentResponse>(
            method: GetModuleScreenMethod.Instance.Name,
            arg1: new SduiScreenRequest
            {
                NodeId = TestNode.Home,
                ModuleId = new ModuleId(Value: "core.diagnostics"),
            },
            cancellationToken: token
        );
        ModuleActionSuccessResult success = (ModuleActionSuccessResult)response.Result;
        await Assert.That(value: success.Screen.ScreenId).IsEqualTo(expected: "test.screen");

        Task<Exception?> closed = connection.WaitUntilClosedAsync(cancellationToken: token);
        received.Transport.Abort();
        await closed;

        await connection.ConnectAsync(cancellationToken: token);
        RegisterNodeResult reconnected = await connection.InvokeAsync(
            method: RegisterNodeMethod.Instance,
            request: request,
            cancellationToken: token
        );
        await Assert.That(value: reconnected.IsSuccess).IsTrue();

        AgentRegistration second = await server.ReceiveAsync(cancellationToken: token);
        await Assert.That(value: second.ConnectionId).IsEqualTo(expected: connection.ConnectionId);
        await Assert.That(value: second.ConnectionId).IsNotEqualTo(notExpected: received.ConnectionId);
        await connection.DisconnectAsync(cancellationToken: token);
    }
}
