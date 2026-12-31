using DockCore.ControlPlane.Api.Hubs.Agents.Pipeline;
using DockCore.ControlPlane.Api.Nodes;
using DockCore.ControlPlane.Api.Nodes.Models;
using DockCore.Sdk.Results;
using DockCore.Shared.Errors;
using DockCore.Shared.Results;
using DockCore.Tests.Fixtures.Common;
using DockCore.Tests.Fixtures.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;

namespace DockCore.Tests.Api.Hubs;

/// <summary>Проверяет классификацию транспортных сбоев при гонке с OnDisconnectedAsync.</summary>
public sealed class AgentCallExceptionMiddlewareTests
{
    /// <summary>Отмена со стороны SignalR до обновления реестра классифицируется как потеря связи.</summary>
    [Test]
    public async Task OperationCanceledBeforeDisconnect_ShouldReturnConnectionLost()
    {
        NodeRegistry registry = AgentCallFixture.CreateOnlineRegistry(
            aborted: CancellationToken.None,
            connection: out NodeConnection connection
        );
        AgentCallExceptionMiddleware middleware = new AgentCallExceptionMiddleware(
            registry: registry,
            logger: NullLogger<AgentCallExceptionMiddleware>.Instance
        );
        ResolvedAgentCall call = AgentCallFixture.CreateCall(connection: connection);

        AgentCallResult result = await middleware.InvokeAsync(
            input: call,
            next: new ThrowingAgentCallHandler(error: new OperationCanceledException()),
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
        NodeRegistry registry = AgentCallFixture.CreateOnlineRegistry(
            aborted: aborted.Token,
            connection: out NodeConnection connection
        );
        AgentCallExceptionMiddleware middleware = new AgentCallExceptionMiddleware(
            registry: registry,
            logger: NullLogger<AgentCallExceptionMiddleware>.Instance
        );
        ResolvedAgentCall call = AgentCallFixture.CreateCall(connection: connection);

        AgentCallResult result = await middleware.InvokeAsync(
            input: call,
            next: new ThrowingAgentCallHandler(error: new HubException(message: "Connection closed.")),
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
        NodeRegistry registry = AgentCallFixture.CreateOnlineRegistry(
            aborted: CancellationToken.None,
            connection: out NodeConnection connection
        );
        AgentCallExceptionMiddleware middleware = new AgentCallExceptionMiddleware(
            registry: registry,
            logger: NullLogger<AgentCallExceptionMiddleware>.Instance
        );
        ResolvedAgentCall call = AgentCallFixture.CreateCall(connection: connection);

        AgentCallResult result = await middleware.InvokeAsync(
            input: call,
            next: new ThrowingAgentCallHandler(error: new HubException(message: "Missing handler.")),
            cancellationToken: CancellationToken.None
        );

        await Assert.That(value: result.Case).IsEqualTo(
            expected: new AgentInvocationFailedError { NodeId = TestNode.Home }
        );
    }
}
