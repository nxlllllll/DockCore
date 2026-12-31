using DockCore.ControlPlane.Api.Nodes;
using DockCore.ControlPlane.Api.Nodes.Models;
using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Modules.Enums;
using DockCore.Sdk.Modules.Models;
using DockCore.Shared.Transport;
using DockCore.Tests.Fixtures.Common;
using Microsoft.Extensions.Time.Testing;

namespace DockCore.Tests.Api.Nodes;

/// <summary>Проверяет регистрацию узлов и обработку событий разных подключений.</summary>
public sealed class NodeRegistryTests
{
    private static readonly NodeId Home = TestNode.Home;
    private static readonly ConnectionId First = new ConnectionId(Value: "first");
    private static readonly ConnectionId Second = new ConnectionId(Value: "second");
    private static readonly RoundTripMeasurement Measurement = new RoundTripMeasurement(
        ConnectionId: First,
        Elapsed: TimeSpan.FromMilliseconds(value: 25)
    );

    private readonly FakeTimeProvider _clock = new FakeTimeProvider(startDateTime: DateTimeOffset.UnixEpoch);
    private readonly NodeRegistry _registry = new NodeRegistry();

    /// <summary>События неизвестного узла не создают запись в реестре.</summary>
    [Test]
    public async Task UnknownNode_ShouldIgnoreConnectionEvents()
    {
        await Assert.That(value: _registry.Find(nodeId: Home)).IsNull();
        await Assert.That(value: _registry.Disconnect(nodeId: Home, connectionId: First)).IsFalse();
        await Assert.That(value: _registry.RecordRoundTripTime(nodeId: Home, measurement: Measurement)).IsFalse();
        await Assert.That(value: _registry.Nodes).IsEmpty();
    }

    /// <summary>Регистрация сохраняет время и независимую копию списка модулей.</summary>
    [Test]
    public async Task Register_ShouldSnapshotModulesAndRegistrationTime()
    {
        List<ModuleInfo> modules = [CreateModule(state: ModuleState.Running), CreateModule(state: ModuleState.Faulted)];
        RegisteredNode node = CreateNode(nodeId: Home, connectionId: First, modules: modules);
        _registry.Register(node: node);
        modules.Clear();
        _clock.Advance(delta: TimeSpan.FromMinutes(value: 1));

        RegisteredNode current = _registry.Nodes.Single();
        await Assert.That(value: current.IsOnline).IsTrue();
        await Assert.That(value: current.Connection!.Id).IsEqualTo(expected: First);
        await Assert.That(value: current.Connection.RegisteredAt).IsEqualTo(expected: DateTimeOffset.UnixEpoch);
        await Assert.That(value: current.Connection.LastRoundTripTime).IsNull();
        await Assert.That(value: current.Modules.Length).IsEqualTo(expected: 2);
        await Assert.That(value: current.Modules[0].State).IsEqualTo(expected: ModuleState.Running);
        await Assert.That(value: current.Modules[1].State).IsEqualTo(expected: ModuleState.Faulted);
    }

    /// <summary>Разные GUID разделяют узлы, а регистр важен для идентификаторов подключений.</summary>
    [Test]
    public async Task Register_ShouldDistinguishNodesAndCaseSensitiveConnections()
    {
        NodeId other = TestNode.Other;
        _registry.Register(node: CreateNode(nodeId: Home, connectionId: First));
        _registry.Register(node: CreateNode(nodeId: other, connectionId: Second));

        bool disconnected = _registry.Disconnect(nodeId: Home, connectionId: new ConnectionId(Value: "FIRST"));
        await Assert.That(value: disconnected).IsFalse();
        await Assert.That(value: _registry.Nodes.Count).IsEqualTo(expected: 2);
        NodeId sameNode = NodeId.Parse(value: TestNode.Id.ToUpperInvariant());
        await Assert.That(value: _registry.Find(nodeId: sameNode)!.Connection!.Id)
            .IsEqualTo(expected: First);
        await Assert.That(value: _registry.Find(nodeId: other)!.Connection!.Id).IsEqualTo(expected: Second);
    }

    /// <summary>Новое измерение заменяет предыдущее, не меняя уже выданные снимки.</summary>
    [Test]
    public async Task RecordRoundTripTime_ShouldPublishLatestMeasurement()
    {
        _registry.Register(node: CreateNode(nodeId: Home, connectionId: First));
        bool recorded = _registry.RecordRoundTripTime(nodeId: Home, measurement: Measurement);
        RegisteredNode previous = _registry.Find(nodeId: Home)!;
        RoundTripMeasurement next = Measurement with { Elapsed = TimeSpan.FromMilliseconds(value: 10) };
        bool updated = _registry.RecordRoundTripTime(nodeId: Home, measurement: next);

        await Assert.That(value: recorded).IsTrue();
        await Assert.That(value: updated).IsTrue();
        await Assert.That(value: previous.Connection!.LastRoundTripTime).IsEqualTo(expected: Measurement.Elapsed);
        await Assert.That(value: _registry.Find(nodeId: Home)!.Connection!.LastRoundTripTime)
            .IsEqualTo(expected: next.Elapsed);
    }

    /// <summary>Отключение сохраняет узел и модули, но исключает запоздалые ответы.</summary>
    [Test]
    public async Task Disconnect_ShouldKeepNodeOfflineUntilNextRegistration()
    {
        RegisteredNode node = CreateNode(
            nodeId: Home,
            connectionId: First,
            modules: [CreateModule(state: ModuleState.Running)]
        );
        _registry.Register(node: node);
        _registry.RecordRoundTripTime(nodeId: Home, measurement: Measurement);

        bool disconnected = _registry.Disconnect(nodeId: Home, connectionId: new ConnectionId(Value: "first"));
        await Assert.That(value: disconnected).IsTrue();
        await Assert.That(value: _registry.Disconnect(nodeId: Home, connectionId: First)).IsFalse();
        await Assert.That(value: _registry.RecordRoundTripTime(nodeId: Home, measurement: Measurement)).IsFalse();

        RegisteredNode offline = _registry.Nodes.Single();
        await Assert.That(value: offline.IsOnline).IsFalse();
        await Assert.That(value: offline.Connection).IsNull();
        await Assert.That(value: offline.Info).IsEqualTo(expected: node.Info);
        await Assert.That(value: offline.Modules.Single()).IsEqualTo(expected: node.Modules.Single());

        _registry.Register(node: CreateNode(nodeId: Home, connectionId: Second));
        await Assert.That(value: _registry.Nodes.Single().Connection!.Id).IsEqualTo(expected: Second);
    }

    /// <summary>Новое подключение заменяет все данные и не наследует RTT предыдущего.</summary>
    [Test]
    public async Task Register_ShouldIgnoreStaleEventsAfterReconnect()
    {
        _registry.Register(node: CreateNode(nodeId: Home, connectionId: First));
        _registry.RecordRoundTripTime(nodeId: Home, measurement: Measurement);
        _clock.Advance(delta: TimeSpan.FromMinutes(value: 1));
        RegisteredNode next = CreateNode(
            nodeId: Home,
            connectionId: Second,
            modules: [CreateModule(state: ModuleState.Faulted)]
        );
        _registry.Register(node: next);

        await Assert.That(value: _registry.Disconnect(nodeId: Home, connectionId: First)).IsFalse();
        await Assert.That(value: _registry.RecordRoundTripTime(nodeId: Home, measurement: Measurement)).IsFalse();
        RegisteredNode current = _registry.Nodes.Single();
        await Assert.That(value: current).IsEqualTo(expected: next);
        await Assert.That(value: current.Connection!.LastRoundTripTime).IsNull();
        await Assert.That(value: current.Connection.RegisteredAt).IsEqualTo(expected: _clock.GetUtcNow());
    }

    /// <summary>Регистрация отключённого снимка не заменяет активное подключение.</summary>
    [Test]
    public async Task Register_ShouldRejectOfflineSnapshot()
    {
        RegisteredNode node = CreateNode(nodeId: Home, connectionId: First);
        _registry.Register(node: node);

        Assert.Throws<ArgumentException>(action: () => _registry.Register(node: node with { Connection = null }));
        await Assert.That(value: _registry.Find(nodeId: Home)).IsEqualTo(expected: node);
    }

    /// <summary>События старого подключения не могут перезаписать параллельную регистрацию.</summary>
    [Test]
    public async Task Register_ShouldSurviveConcurrentDisconnectAndMeasurement()
    {
        RegisteredNode first = CreateNode(nodeId: Home, connectionId: First);
        RegisteredNode second = CreateNode(nodeId: Home, connectionId: Second);
        _registry.Register(node: first);

        Parallel.Invoke(actions: [
            () => _registry.Disconnect(nodeId: Home, connectionId: First),
            () => _registry.RecordRoundTripTime(nodeId: Home, measurement: Measurement),
            () => _registry.Register(node: second),
        ]);

        await Assert.That(value: _registry.Nodes.Single()).IsEqualTo(expected: second);
    }

    private RegisteredNode CreateNode(
        NodeId nodeId,
        ConnectionId connectionId,
        IReadOnlyList<ModuleInfo>? modules = null)
    {
        RegisterNodeRequest request = new RegisterNodeRequest
        {
            Node = new NodeInfo
            {
                HostName = "HOME-PC",
                Platform = ModulePlatforms.Linux,
                AgentVersion = new Version(major: 1, minor: 0),
                SdkVersion = new Version(major: 1, minor: 0),
            },
            Modules = modules ?? [],
        };

        RegisteredNodeFactory factory = new RegisteredNodeFactory(timeProvider: _clock);
        return factory.Create(nodeId: nodeId, request: request, connectionId: connectionId);
    }

    private static ModuleInfo CreateModule(ModuleState state)
        => new ModuleInfo
        {
            Manifest = new ModuleManifest
            {
                Id = new ModuleId(Value: state.ToString()),
                DisplayName = state.ToString(),
                Version = new Version(major: 1, minor: 0),
            },
            State = state,
        };
}
