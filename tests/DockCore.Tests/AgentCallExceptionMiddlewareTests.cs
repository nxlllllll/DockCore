using DockCore.ControlPlane.Api.Hubs.Agents.Pipeline;
using DockCore.ControlPlane.Api.Nodes;
using DockCore.ControlPlane.Api.Nodes.Models;
using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Modules.Enums;
using DockCore.Sdk.Modules.Routing;
using DockCore.Sdk.Results;
using DockCore.Shared.Errors;
using DockCore.Shared.Pipelines;
using DockCore.Shared.Results;
using DockCore.Shared.Transport;
using DockCore.Shared.Transport.Methods;
using DockCore.Tests.Fixtures;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;

namespace DockCore.Tests;

/// <summary>Проверяет классификацию транспортных сбоев при гонке с OnDisconnectedAsync.</summary>
public sealed class AgentCallExceptionMiddlewareTests
{
    private static readonly SduiScreenRequest Screen = new SduiScreenRequest
    {
        NodeId = TestNode.Home,
        ModuleId = new ModuleId(Value: "core.diagnostics"),
        Route = ModuleRoute.Parse(subPath: ""),
    };

    /// <summary>Отмена со стороны SignalR до обновления реестра классифицируется как потеря связи.</summary>
    [Test]
    public async Task OperationCanceledBeforeDisconnect_ShouldReturnConnectionLost()
    {
        NodeRegistry registry = CreateOnlineRegistry(
            aborted: CancellationToken.None,
            connection: out NodeConnection connection
        );
        AgentCallExceptionMiddleware middleware = new AgentCallExceptionMiddleware(
            registry: registry,
            logger: NullLogger<AgentCallExceptionMiddleware>.Instance
        );
        ResolvedAgentCall call = CreateCall(connection: connection);

        AgentCallResult result = await middleware.InvokeAsync(
            input: call,
            next: new ThrowingHandler(error: new OperationCanceledException()),
            cancellationToken: CancellationToken.None
        );

        await Assert.That(value: result.Case).IsEqualTo(
            expected: new AgentConnectionLostError { NodeId = TestNode.Home }
        );
    }

    /// <summary>HubException при уже отменённом ConnectionAborted классифицируется как потеря связи.</summary>
    [Test]
    public async Task HubExceptionWithAbortedConnection_ShouldReturnConnectionLost()
    {
        using CancellationTokenSource aborted = new CancellationTokenSource();
        await aborted.CancelAsync();
        NodeRegistry registry = CreateOnlineRegistry(
            aborted: aborted.Token,
            connection: out NodeConnection connection
        );
        AgentCallExceptionMiddleware middleware = new AgentCallExceptionMiddleware(
            registry: registry,
            logger: NullLogger<AgentCallExceptionMiddleware>.Instance
        );
        ResolvedAgentCall call = CreateCall(connection: connection);

        AgentCallResult result = await middleware.InvokeAsync(
            input: call,
            next: new ThrowingHandler(error: new HubException(message: "Connection closed.")),
            cancellationToken: CancellationToken.None
        );

        await Assert.That(value: result.Case).IsEqualTo(
            expected: new AgentConnectionLostError { NodeId = TestNode.Home }
        );
    }

    /// <summary>HubException на живом подключении остаётся ошибкой вызова агента.</summary>
    [Test]
    public async Task HubExceptionOnLiveConnection_ShouldReturnInvocationFailed()
    {
        NodeRegistry registry = CreateOnlineRegistry(
            aborted: CancellationToken.None,
            connection: out NodeConnection connection
        );
        AgentCallExceptionMiddleware middleware = new AgentCallExceptionMiddleware(
            registry: registry,
            logger: NullLogger<AgentCallExceptionMiddleware>.Instance
        );
        ResolvedAgentCall call = CreateCall(connection: connection);

        AgentCallResult result = await middleware.InvokeAsync(
            input: call,
            next: new ThrowingHandler(error: new HubException(message: "Missing handler.")),
            cancellationToken: CancellationToken.None
        );

        await Assert.That(value: result.Case).IsEqualTo(
            expected: new AgentInvocationFailedError { NodeId = TestNode.Home }
        );
    }

    private static NodeRegistry CreateOnlineRegistry(CancellationToken aborted, out NodeConnection connection)
    {
        NodeRegistry registry = new NodeRegistry();
        RegisteredNodeFactory factory = new RegisteredNodeFactory(timeProvider: TimeProvider.System);
        RegisterNodeRequest request = new RegisterNodeRequest
        {
            Node = new NodeInfo
            {
                HostName = "HOME-PC",
                Platform = ModulePlatforms.Linux,
                AgentVersion = new Version(major: 1, minor: 0, build: 0, revision: 0),
                SdkVersion = new Version(major: 1, minor: 0, build: 0, revision: 0),
            },
            Modules = [],
        };
        RegisteredNode node = factory.Create(
            nodeId: TestNode.Home,
            request: request,
            connectionId: new ConnectionId(Value: "conn-1"),
            connectionAborted: aborted
        );
        registry.Register(node: node);
        connection = node.Connection!;
        return registry;
    }

    private static ResolvedAgentCall CreateCall(NodeConnection connection)
        => new ResolvedAgentCall(
            Request: AgentCallRequest.Create(method: GetModuleScreenMethod.Instance, request: Screen),
            Connection: connection,
            Client: null!
        );

    private sealed class ThrowingHandler(Exception error)
        : IRequestHandler<ResolvedAgentCall, AgentCallResult>
    {
        public Task<AgentCallResult> HandleAsync(
            ResolvedAgentCall input,
            CancellationToken cancellationToken)
            => Task.FromException<AgentCallResult>(exception: error);
    }
}
