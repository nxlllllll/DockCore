using DockCore.ControlPlane.Api.Nodes.Models;
using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Modules.Enums;
using DockCore.Sdk.Modules.Errors;
using DockCore.Sdk.Modules.Results;
using DockCore.Sdk.Modules.Routing;
using DockCore.Sdk.Results;
using DockCore.Sdk.Sdui.Models;
using DockCore.Shared.Errors;
using DockCore.Shared.Results;
using DockCore.Shared.Transport;
using DockCore.Shared.Transport.Methods;
using DockCore.Tests.Fixtures;
using DockCore.Tests.Fixtures.Modules;
using DockCore.Tests.Fixtures.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace DockCore.Tests;

/// <summary>Проверяет вызовы из Control Plane через хаб с аутентификацией и TLS.</summary>
public sealed class AgentClientTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(seconds: 30);
    private static readonly ModuleId Module = new ModuleId(Value: "test.client");
    private static readonly SduiScreenRequest Screen = new SduiScreenRequest
    {
        NodeId = TestNode.Home,
        ModuleId = Module,
        Route = ModuleRoute.Parse(subPath: "log/today"),
    };

    private static readonly SduiActionRequest Action = new SduiActionRequest
    {
        NodeId = TestNode.Home,
        ModuleId = Module,
        Command = "start",
    };

    /// <summary>Задержка модуля входит в RTT даже при ответе с ошибкой команды.</summary>
    [Test]
    public async Task Calls_ShouldMeasureBothScreenAndModuleFailure()
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: Timeout);
        CancellationToken token = timeout.Token;
        FakeTimeProvider clock = new FakeTimeProvider();
        await using ControlPlaneServer server = new ControlPlaneServer(clock: clock);
        await server.StartAsync(cancellationToken: token);
        TimeSpan delay = TimeSpan.FromMilliseconds(milliseconds: 125);
        await using DispatchTestModule module = new DispatchTestModule(id: Module)
        {
            OnInvoke = () => clock.Advance(delta: delay),
            Result = ModuleActionResult.InvalidPayload(reason: "Missing input.", fieldName: "name"),
        };
        using IHost agent = server.CreateAgent(module: module);
        await agent.StartAsync(cancellationToken: token);
        await server.Log.ReadAsync(cancellationToken: token);

        var screen = await server.Agents.GetModuleScreenAsync(request: Screen, cancellationToken: token);
        await Assert.That(value: screen.IsSuccess).IsTrue();
        var rendered = (ModuleActionSuccessResult)screen.Case;
        await Assert.That(value: rendered.Screen.ScreenId).IsEqualTo(expected: DispatchTestModule.Screen.ScreenId);
        await Assert.That(value: module.RenderContext!.Route).IsEqualTo(expected: Screen.Route);
        await Assert.That(value: CurrentConnection(server: server).LastRoundTripTime).IsEqualTo(expected: delay);

        delay = TimeSpan.FromMilliseconds(milliseconds: 350);
        var action = await server.Agents.ExecuteActionAsync(request: Action, cancellationToken: token);
        await Assert.That(value: action.HasResponse).IsTrue();
        await Assert.That(value: action.IsFailure).IsTrue();
        await Assert.That(value: action.Case).IsEqualTo(
            expected: new InvalidPayloadError { Reason = "Missing input.", FieldName = "name" });
        await Assert.That(value: module.ActionContext!.Command).IsEqualTo(expected: Action.Command);
        await Assert.That(value: CurrentConnection(server: server).LastRoundTripTime).IsEqualTo(expected: delay);
        await Assert.That(value: module.Calls).IsEqualTo(expected: 2);
        await agent.StopAsync(cancellationToken: token);
    }

    /// <summary>Клиент различает незнакомый узел и узел без подключения.</summary>
    [Test]
    public async Task UnavailableNode_ShouldDistinguishUnknownAndOffline()
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: Timeout);
        CancellationToken token = timeout.Token;
        await using ControlPlaneServer server = new ControlPlaneServer();
        await server.StartAsync(cancellationToken: token);
        var unknown = await server.Agents.GetModuleScreenAsync(request: Screen, cancellationToken: token);
        await Assert.That(value: unknown.Case).IsEqualTo(expected: new NodeNotFoundError { NodeId = TestNode.Home });

        using IHost agent = server.CreateAgent();
        await agent.StartAsync(cancellationToken: token);
        await server.Log.ReadAsync(cancellationToken: token);
        await agent.StopAsync(cancellationToken: token);
        await server.Log.ReadAsync(cancellationToken: token);
        var offline = await server.Agents.ExecuteActionAsync(request: Action, cancellationToken: token);
        await Assert.That(value: offline.HasResponse).IsFalse();
        await Assert.That(value: offline.Case).IsEqualTo(expected: new NodeOfflineError { NodeId = TestNode.Home });
    }

    /// <summary>Таймаут и отмена не повторяют команду и не меняют последнее измерение.</summary>
    [Test]
    [Arguments(values: false)]
    [Arguments(values: true)]
    public async Task InterruptedAction_ShouldKeepLastMeasurement(bool cancel)
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: Timeout);
        using CancellationTokenSource caller = CancellationTokenSource.CreateLinkedTokenSource(token: timeout.Token);
        CancellationToken token = timeout.Token;
        FakeTimeProvider clock = new FakeTimeProvider();
        await using ControlPlaneServer server = new ControlPlaneServer(clock: clock, requestTimeout: "00:00:02");
        await server.StartAsync(cancellationToken: token);
        TaskCompletionSource started = new TaskCompletionSource(
            creationOptions: TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource resume = new TaskCompletionSource(
            creationOptions: TaskCreationOptions.RunContinuationsAsynchronously);
        await using DispatchTestModule module = new DispatchTestModule(id: Module)
        {
            OnInvoke = () => started.TrySetResult(),
            ResumeExecution = resume.Task,
        };
        using IHost agent = server.CreateAgent(module: module);
        await agent.StartAsync(cancellationToken: token);
        await server.Log.ReadAsync(cancellationToken: token);
        var screen = await server.Agents.GetModuleScreenAsync(
            request: Screen with { ModuleId = new ModuleId(Value: "core.diagnostics"), Route = ModuleRoute.Main },
            cancellationToken: token
        );
        await Assert.That(value: screen.IsSuccess).IsTrue();
        NodeConnection before = CurrentConnection(server: server);
        await Assert.That(value: before.LastRoundTripTime).IsNotNull();

        try
        {
            Task<AgentCallResult> pending = server.Agents.ExecuteActionAsync(
                request: Action, cancellationToken: caller.Token);
            await started.Task.WaitAsync(cancellationToken: token);
            clock.Advance(delta: TimeSpan.FromSeconds(seconds: 1));
            await Assert.That(value: pending.IsCompleted).IsFalse();
            if (cancel)
            {
                await caller.CancelAsync();
                var error = await Assert.ThrowsAsync<OperationCanceledException>(action: async () => await pending);
                await Assert.That(value: error!.CancellationToken).IsEqualTo(expected: caller.Token);
            }
            else
            {
                clock.Advance(delta: TimeSpan.FromSeconds(seconds: 1));
                var result = await pending.WaitAsync(cancellationToken: token);
                await Assert.That(value: result.Case).IsEqualTo(
                    expected: new AgentTimeoutError { NodeId = TestNode.Home });
            }
        }
        finally
        {
            resume.TrySetResult();
        }

        await Assert.That(value: CurrentConnection(server: server)).IsSameReferenceAs(expected: before);
        await Assert.That(value: module.Calls).IsEqualTo(expected: 1);
        await agent.StopAsync(cancellationToken: token);
    }

    /// <summary>Ответ прежнего агента не меняет RTT нового и не повторяет команду.</summary>
    [Test]
    public async Task ReplacedConnection_ShouldDiscardStaleResult()
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: Timeout);
        CancellationToken token = timeout.Token;
        await using ControlPlaneServer server = new ControlPlaneServer();
        await server.StartAsync(cancellationToken: token);
        TaskCompletionSource started = new TaskCompletionSource(
            creationOptions: TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource resume = new TaskCompletionSource(
            creationOptions: TaskCreationOptions.RunContinuationsAsynchronously);
        await using DispatchTestModule firstModule = new DispatchTestModule(id: Module)
        {
            OnInvoke = () => started.TrySetResult(),
            ResumeExecution = resume.Task,
        };
        await using DispatchTestModule secondModule = new DispatchTestModule(id: Module);
        using IHost first = server.CreateAgent(module: firstModule);
        using IHost second = server.CreateAgent(module: secondModule);
        await first.StartAsync(cancellationToken: token);
        await server.Log.ReadAsync(cancellationToken: token);
        var pending = server.Agents.ExecuteActionAsync(request: Action, cancellationToken: token);
        try
        {
            await started.Task.WaitAsync(cancellationToken: token);
            await second.StartAsync(cancellationToken: token);
            await server.Log.ReadAsync(cancellationToken: token);
        }
        finally
        {
            resume.TrySetResult();
        }

        var stale = await pending;
        await Assert.That(value: stale.Case).IsEqualTo(
            expected: new AgentConnectionLostError { NodeId = TestNode.Home });
        await Assert.That(value: CurrentConnection(server: server).LastRoundTripTime).IsNull();
        await Assert.That(value: secondModule.Calls).IsZero();

        var current = await server.Agents.GetModuleScreenAsync(request: Screen, cancellationToken: token);
        await Assert.That(value: current.IsSuccess).IsTrue();
        await Assert.That(value: firstModule.Calls).IsEqualTo(expected: 1);
        await Assert.That(value: secondModule.Calls).IsEqualTo(expected: 1);
        await Assert.That(value: CurrentConnection(server: server).LastRoundTripTime).IsNotNull();
        await first.StopAsync(cancellationToken: token);
        await second.StopAsync(cancellationToken: token);
    }

    /// <summary>Обрыв соединения во время команды возвращает ошибку связи до таймаута.</summary>
    [Test]
    public async Task DisconnectDuringAction_ShouldFailWithoutWaitingForTimeout()
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: Timeout);
        CancellationToken token = timeout.Token;
        await using ControlPlaneServer server = new ControlPlaneServer(clock: new FakeTimeProvider());
        await server.StartAsync(cancellationToken: token);
        await using HubConnection client = server.CreateClient();
        TaskCompletionSource started = new TaskCompletionSource(
            creationOptions: TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<AgentResponse> resume = new TaskCompletionSource<AgentResponse>(
            creationOptions: TaskCreationOptions.RunContinuationsAsynchronously);
        using IDisposable handler = client.On<SduiActionRequest, AgentResponse>(
            methodName: ExecuteActionMethod.Instance.Name,
            handler: async _ =>
            {
                started.TrySetResult();
                return await resume.Task.WaitAsync(cancellationToken: token);
            }
        );
        await RegisterAsync(client: client, cancellationToken: token);
        var pending = server.Agents.ExecuteActionAsync(request: Action, cancellationToken: token);
        await started.Task.WaitAsync(cancellationToken: token);
        Task stop = client.StopAsync(cancellationToken: token);
        try
        {
            var result = await pending.WaitAsync(cancellationToken: token);
            await Assert.That(value: result.Case).IsEqualTo(
                expected: new AgentConnectionLostError { NodeId = TestNode.Home });
        }
        finally
        {
            resume.TrySetResult(result: new AgentResponse(result: ModuleActionResult.UnknownCommand(command: "start")));
            await stop;
        }
    }

    /// <summary>Отсутствие обработчика не раскрывает детали SignalR и не даёт измерения.</summary>
    [Test]
    public async Task MissingHandler_ShouldReturnPublicFailure()
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: Timeout);
        CancellationToken token = timeout.Token;
        await using ControlPlaneServer server = new ControlPlaneServer();
        await server.StartAsync(cancellationToken: token);
        await using HubConnection client = server.CreateClient();
        await RegisterAsync(client: client, cancellationToken: token);
        var result = await server.Agents.GetModuleScreenAsync(request: Screen, cancellationToken: token);
        await Assert.That(value: result.Case).IsEqualTo(
            expected: new AgentInvocationFailedError { NodeId = TestNode.Home });
        await Assert.That(value: CurrentConnection(server: server).LastRoundTripTime).IsNull();
    }

    /// <summary>Пустой или некорректный ответ агента переводится в ошибку вызова без записи RTT.</summary>
    [Test]
    [Arguments(values: true)]
    [Arguments(values: false)]
    public async Task MalformedResponse_ShouldReturnPublicFailureWithoutRoundTripTime(bool nullPayload)
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: Timeout);
        CancellationToken token = timeout.Token;
        await using ControlPlaneServer server = new ControlPlaneServer();
        await server.StartAsync(cancellationToken: token);
        await using HubConnection client = server.CreateClient();
        using IDisposable handler = client.On<SduiScreenRequest, object?>(
            methodName: GetModuleScreenMethod.Instance.Name,
            handler: _ =>
            {
                if (nullPayload)
                    return Task.FromResult<object?>(result: null);

                return Task.FromResult<object?>(result: new { invalid = true });
            }
        );
        await RegisterAsync(client: client, cancellationToken: token);

        AgentCallResult result = await server.Agents.GetModuleScreenAsync(request: Screen, cancellationToken: token);
        await Assert.That(value: result.Case).IsEqualTo(
            expected: new AgentInvocationFailedError { NodeId = TestNode.Home }
        );
        await Assert.That(value: CurrentConnection(server: server).LastRoundTripTime).IsNull();
    }

    /// <summary>Недопустимый интервал ожидания обнаруживается при запуске API.</summary>
    [Test]
    [Arguments(values: "00:00:00")]
    [Arguments(values: "-00:00:01")]
    [Arguments(values: "50.00:00:00")]
    public async Task InvalidTimeout_ShouldFailAtStartup(string value)
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: Timeout);
        await using ControlPlaneServer server = new ControlPlaneServer(requestTimeout: value);
        await Assert.ThrowsAsync<OptionsValidationException>(action: async () =>
            await server.StartAsync(cancellationToken: timeout.Token));
    }

    private static NodeConnection CurrentConnection(ControlPlaneServer server)
        => server.Registry.Find(nodeId: TestNode.Home)!.Connection!;

    private static async Task RegisterAsync(HubConnection client, CancellationToken cancellationToken)
    {
        await client.StartAsync(cancellationToken: cancellationToken);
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
        var registration = await client.InvokeAsync<RegisterNodeResult>(
            methodName: RegisterNodeMethod.Instance.Name, arg1: request, cancellationToken: cancellationToken);
        await Assert.That(value: registration.IsSuccess).IsTrue();
    }
}
