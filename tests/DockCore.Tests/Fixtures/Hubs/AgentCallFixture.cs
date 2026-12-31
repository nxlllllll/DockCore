using DockCore.ControlPlane.Api.Hubs.Agents.Pipeline;
using DockCore.ControlPlane.Api.Nodes;
using DockCore.ControlPlane.Api.Nodes.Models;
using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Modules.Enums;
using DockCore.Sdk.Modules.Routing;
using DockCore.Shared.Transport;
using DockCore.Shared.Transport.Methods;
using DockCore.Tests.Fixtures.Common;

namespace DockCore.Tests.Fixtures.Hubs;

/// <summary>Создаёт тестовые вызовы агента и онлайн-реестр узлов для модульных тестов конвейера.</summary>
internal static class AgentCallFixture
{
    /// <summary>Базовый запрос экрана диагностики для тестового узла.</summary>
    public static SduiScreenRequest ScreenRequest { get; } = new SduiScreenRequest
    {
        NodeId = TestNode.Home,
        ModuleId = new ModuleId(Value: "core.diagnostics"),
        Route = ModuleRoute.Parse(subPath: ""),
    };

    /// <summary>Создаёт реестр с одним зарегистрированным узлом и возвращает его подключение.</summary>
    public static NodeRegistry CreateOnlineRegistry(CancellationToken aborted, out NodeConnection connection)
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

    /// <summary>Создаёт вызов агента с заданным подключением и стандартным методом экрана.</summary>
    public static ResolvedAgentCall CreateCall(NodeConnection connection)
        => new ResolvedAgentCall(
            Request: AgentCallRequest.Create(method: GetModuleScreenMethod.Instance, request: ScreenRequest),
            Connection: connection,
            Client: null!
        );

    /// <summary>Создаёт вызов агента с переопределённым таймаутом на уровне метода.</summary>
    public static ResolvedAgentCall CreateCall(TimeSpan? timeout)
    {
        AgentCallRequest request = AgentCallRequest.Create(
            method: new CustomTimeoutMethod(timeout: timeout),
            request: ScreenRequest
        );
        NodeConnection connection = new NodeConnection
        {
            Id = new ConnectionId(Value: "conn-1"),
            RegisteredAt = DateTimeOffset.UnixEpoch,
        };
        return new ResolvedAgentCall(
            Request: request,
            Connection: connection,
            Client: null!
        );
    }
}
