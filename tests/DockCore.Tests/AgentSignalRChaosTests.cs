using DockCore.Agent.Authentication;
using DockCore.Agent.Modules;
using DockCore.Agent.SignalR;
using DockCore.ControlPlane.Api.Nodes.Models;
using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Modules;
using DockCore.Sdk.Modules.Results;
using DockCore.Sdk.Results;
using DockCore.Sdk.Sdui.Models;
using DockCore.Shared;
using DockCore.Shared.Errors;
using DockCore.Shared.Results;
using DockCore.Shared.Transport;
using DockCore.Shared.Transport.Methods;
using DockCore.Tests.Fixtures;
using DockCore.Tests.Fixtures.Modules;
using DockCore.Tests.Fixtures.SignalR;
using Microsoft.AspNetCore.Http.Connections.Client;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace DockCore.Tests;

/// <summary>Проверяет устойчивость связки Control Plane и агента при сериях обрывов и перезапусках.</summary>
public sealed class AgentSignalRChaosTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(seconds: 30);
    private static readonly ModuleId Diagnostics = new ModuleId(Value: "core.diagnostics");
    private static readonly ModuleId ChaosModule = new ModuleId(Value: "test.chaos");

    /// <summary>Серия последовательных обрывов каждый раз приводит к чистой перерегистрации.</summary>
    [Test]
    public async Task ReconnectStorm_ShouldReRegisterAndServeScreensAfterEachDrop()
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: Timeout);
        CancellationToken token = timeout.Token;
        await using AgentHubServer server = new AgentHubServer();
        await server.StartAsync(cancellationToken: token);
        using IHost agent = CreateAgent(server: server);
        await agent.StartAsync(cancellationToken: token);

        HashSet<string> connectionIds = new HashSet<string>(comparer: StringComparer.Ordinal);
        for (int round = 0; round < 4; round++)
        {
            AgentRegistration registration = await server.ReceiveAsync(cancellationToken: token);
            await Assert.That(value: connectionIds.Add(item: registration.ConnectionId)).IsTrue();

            AgentResponse response = await server.Client(connectionId: registration.ConnectionId)
                .InvokeAsync<AgentResponse>(
                    method: GetModuleScreenMethod.Instance.Name,
                    arg1: new SduiScreenRequest { NodeId = registration.NodeId, ModuleId = Diagnostics },
                    cancellationToken: token
                );
            await Assert.That(value: response.Result).IsTypeOf<ModuleActionSuccessResult>();

            if (round < 3)
                registration.Transport.Abort();
        }

        await Assert.That(value: server.PendingRegistrations).IsZero();
        await agent.StopAsync(cancellationToken: token);
    }

    /// <summary>Обрыв во время выполнения команды не загрязняет RTT нового подключения узла.</summary>
    [Test]
    public async Task InFlightCallDuringReconnect_ShouldFailOldCallAndKeepNewConnectionRttClean()
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: Timeout);
        CancellationToken token = timeout.Token;
        FakeTimeProvider clock = new FakeTimeProvider();
        await using ControlPlaneServer server = new ControlPlaneServer(clock: clock);
        await server.StartAsync(cancellationToken: token);

        TaskCompletionSource started = new TaskCompletionSource(
            creationOptions: TaskCreationOptions.RunContinuationsAsynchronously
        );
        TaskCompletionSource<AgentResponse> release = new TaskCompletionSource<AgentResponse>(
            creationOptions: TaskCreationOptions.RunContinuationsAsynchronously
        );

        await using HubConnection firstClient = server.CreateClient();
        using IDisposable firstHandler = firstClient.On<SduiActionRequest, AgentResponse>(
            methodName: ExecuteActionMethod.Instance.Name,
            handler: async _ =>
            {
                started.TrySetResult();
                return await release.Task.WaitAsync(cancellationToken: token);
            }
        );
        NodeConnection first = await server.RegisterClientAsync(
            client: firstClient,
            cancellationToken: token
        );

        Task<AgentCallResult> inFlight = server.Agents.ExecuteActionAsync(
            request: new SduiActionRequest
            {
                NodeId = TestNode.Home,
                ModuleId = ChaosModule,
                Command = "run",
            },
            cancellationToken: token
        );
        await started.Task.WaitAsync(cancellationToken: token);

        clock.Advance(delta: TimeSpan.FromMilliseconds(milliseconds: 250));
        Task stopping = firstClient.StopAsync(cancellationToken: token);
        try
        {
            AgentCallResult failed = await inFlight;
            await Assert.That(value: failed.Case).IsEqualTo(
                expected: new AgentConnectionLostError { NodeId = TestNode.Home }
            );
        }
        finally
        {
            release.TrySetResult(result: new AgentResponse(result: ModuleActionResult.UnknownCommand(command: "run")));
            await stopping;
        }

        using IHost secondAgent = server.CreateAgent();
        await secondAgent.StartAsync(cancellationToken: token);
        NodeConnection current = await server.WaitForConnectionAsync(
            nodeId: TestNode.Home,
            cancellationToken: token,
            excludedId: first.Id
        );

        await Assert.That(value: current.Id).IsNotEqualTo(notExpected: first.Id);
        await Assert.That(value: current.LastRoundTripTime).IsNull();

        AgentCallResult screen = await server.Agents.GetModuleScreenAsync(
            request: new SduiScreenRequest { NodeId = TestNode.Home, ModuleId = Diagnostics },
            cancellationToken: token
        );
        await Assert.That(value: screen.IsSuccess).IsTrue();
        await Assert.That(value: server.Registry.Find(nodeId: TestNode.Home)!.Connection!.LastRoundTripTime)
            .IsNotNull();
        await secondAgent.StopAsync(cancellationToken: token);
    }

    /// <summary>Успешная регистрация сбрасывает счётчик отказов при повторных циклах переподключения.</summary>
    [Test]
    public async Task RejectionCounter_ShouldResetAfterSuccessfulRegistrationAcrossReconnects()
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: Timeout);
        CancellationToken token = timeout.Token;
        await using AgentHubServer server = new AgentHubServer { ForbidAccess = true };
        await server.StartAsync(cancellationToken: token);

        RetryClock clock = new RetryClock();
        HostApplicationBuilder builder = CreateAgentBuilder(server: server, clock: clock);
        builder.Configuration["AgentHub:MaxRejectionAttempts"] = "3";
        using IHost agent = builder.Build();
        await agent.StartAsync(cancellationToken: token);

        for (int round = 0; round < 2; round++)
        {
            TimeSpan firstDelay = await clock.WaitForRetryAsync(cancellationToken: token);
            clock.Advance(delta: firstDelay);
            TimeSpan secondDelay = await clock.WaitForRetryAsync(cancellationToken: token);
            server.ForbidAccess = false;
            clock.Advance(delta: secondDelay);

            AgentRegistration registration = await server.ReceiveAsync(cancellationToken: token);
            AgentResponse response = await server.Client(connectionId: registration.ConnectionId)
                .InvokeAsync<AgentResponse>(
                    method: GetModuleScreenMethod.Instance.Name,
                    arg1: new SduiScreenRequest { NodeId = registration.NodeId, ModuleId = Diagnostics },
                    cancellationToken: token
                );
            await Assert.That(value: response.Result).IsTypeOf<ModuleActionSuccessResult>();

            if (round == 0)
            {
                server.ForbidAccess = true;
                registration.Transport.Abort();
            }
        }

        await agent.StopAsync(cancellationToken: token);
    }

    /// <summary>Перезапуск сервера на том же порту не мешает агенту переподключиться и продолжить работу.</summary>
    [Test]
    public async Task ServerRestart_ShouldReconnectAndResumeServingRequests()
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: Timeout);
        CancellationToken token = timeout.Token;
        await using AgentHubServer server = new AgentHubServer();
        await server.StartAsync(cancellationToken: token);

        RetryClock clock = new RetryClock();
        using IHost agent = CreateAgent(server: server, clock: clock);
        await agent.StartAsync(cancellationToken: token);

        AgentRegistration first = await server.ReceiveAsync(cancellationToken: token);
        AgentResponse initial = await server.Client(connectionId: first.ConnectionId).InvokeAsync<AgentResponse>(
            method: GetModuleScreenMethod.Instance.Name,
            arg1: new SduiScreenRequest { NodeId = first.NodeId, ModuleId = Diagnostics },
            cancellationToken: token
        );
        await Assert.That(value: initial.Result).IsTypeOf<ModuleActionSuccessResult>();

        await server.StopAsync();
        TimeSpan retryDelay = await clock.WaitForRetryAsync(cancellationToken: token);
        await server.StartAsync(cancellationToken: token);
        clock.Advance(delta: retryDelay);

        AgentRegistration second = await server.ReceiveAsync(cancellationToken: token);
        await Assert.That(value: second.ConnectionId).IsNotEqualTo(notExpected: first.ConnectionId);

        AgentResponse resumed = await server.Client(connectionId: second.ConnectionId).InvokeAsync<AgentResponse>(
            method: GetModuleScreenMethod.Instance.Name,
            arg1: new SduiScreenRequest { NodeId = second.NodeId, ModuleId = Diagnostics },
            cancellationToken: token
        );
        await Assert.That(value: resumed.Result).IsTypeOf<ModuleActionSuccessResult>();
        await agent.StopAsync(cancellationToken: token);
    }

    /// <summary>Параллельная пачка вызовов при обрыве завершается без зависаний, после реконнекта все вызовы успешны.</summary>
    [Test]
    public async Task ConcurrentCallsDuringTransportDrop_ShouldSettleCleanlyAndRecover()
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: Timeout);
        CancellationToken token = timeout.Token;
        await using AgentHubServer server = new AgentHubServer();
        await server.StartAsync(cancellationToken: token);

        const int batchSize = 6;
        int entered = 0;
        TaskCompletionSource allEntered = new TaskCompletionSource(
            creationOptions: TaskCreationOptions.RunContinuationsAsynchronously
        );
        TaskCompletionSource release = new TaskCompletionSource(
            creationOptions: TaskCreationOptions.RunContinuationsAsynchronously
        );
        await using DispatchTestModule module = new DispatchTestModule(id: ChaosModule)
        {
            OnInvoke = () =>
            {
                if (Interlocked.Increment(location: ref entered) == batchSize)
                    allEntered.TrySetResult();
            },
            ResumeExecution = release.Task,
        };

        using IHost agent = CreateAgent(server: server, module: module);
        await agent.StartAsync(cancellationToken: token);
        AgentRegistration first = await server.ReceiveAsync(cancellationToken: token);

        ISingleClientProxy firstClient = server.Client(connectionId: first.ConnectionId);
        Task<AgentResponse>[] inFlight = Enumerable.Range(start: 0, count: batchSize)
            .Select(selector: i => firstClient.InvokeAsync<AgentResponse>(
                method: ExecuteActionMethod.Instance.Name,
                arg1: new SduiActionRequest
                {
                    NodeId = first.NodeId,
                    ModuleId = ChaosModule,
                    Command = $"cmd-{i}",
                },
                cancellationToken: token
            ))
            .ToArray();

        await allEntered.Task.WaitAsync(cancellationToken: token);
        first.Transport.Abort();

        foreach (Task<AgentResponse> call in inFlight)
        {
            Exception? error = await Assert.ThrowsAsync<Exception>(
                action: async () => await call.WaitAsync(cancellationToken: token)
            );
            await Assert.That(
                value: error is OperationCanceledException or HubException or IOException
            ).IsTrue();
        }

        release.TrySetResult();
        AgentRegistration second = await server.ReceiveAsync(cancellationToken: token);
        await Assert.That(value: second.ConnectionId).IsNotEqualTo(notExpected: first.ConnectionId);

        ISingleClientProxy secondClient = server.Client(connectionId: second.ConnectionId);
        Task<AgentResponse>[] recovered = Enumerable.Range(start: 0, count: batchSize)
            .Select(selector: i => secondClient.InvokeAsync<AgentResponse>(
                method: ExecuteActionMethod.Instance.Name,
                arg1: new SduiActionRequest
                {
                    NodeId = second.NodeId,
                    ModuleId = ChaosModule,
                    Command = $"recovered-{i}",
                },
                cancellationToken: token
            ))
            .ToArray();

        AgentResponse[] responses = await Task.WhenAll(tasks: recovered);
        foreach (AgentResponse response in responses)
            await Assert.That(value: response.Result).IsTypeOf<ModuleActionSuccessResult>();

        await agent.StopAsync(cancellationToken: token);
    }

    private static IHost CreateAgent(AgentHubServer server, IDockModule? module = null, TimeProvider? clock = null)
        => CreateAgentBuilder(server: server, module: module, clock: clock).Build();

    private static HostApplicationBuilder CreateAgentBuilder(
        AgentHubServer server,
        IDockModule? module = null,
        TimeProvider? clock = null)
    {
        HostApplicationBuilder builder = Host.CreateApplicationBuilder();
        builder.AddDockCoreDefaults();
        builder.Logging.ClearProviders();
        builder.Configuration["AgentHub:Url"] = server.HubUrl;
        builder.Configuration["AgentHub:Token"] = TestNode.Token;
        builder.Services.AddSingleton<IConfigureOptions<HttpConnectionOptions>>(implementationInstance: server.Tls);
        if (clock is not null)
            builder.Services.Replace(descriptor: ServiceDescriptor.Singleton(implementationInstance: clock));
        if (module is not null)
            builder.Services.AddSingleton(implementationInstance: module);

        builder.Services.AddNodeCredentials();
        builder.Services.AddDockCoreModules();
        builder.Services.AddAgentSignalR(configuration: builder.Configuration);
        return builder;
    }
}
