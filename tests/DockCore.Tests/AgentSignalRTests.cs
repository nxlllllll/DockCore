using System.Net;
using System.Text.Json.Nodes;
using DockCore.Agent.Authentication;
using DockCore.Agent.Modules;
using DockCore.Agent.SignalR;
using DockCore.Agent.SignalR.Pipeline;
using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Modules;
using DockCore.Sdk.Modules.Errors;
using DockCore.Sdk.Modules.Models;
using DockCore.Sdk.Modules.Results;
using DockCore.Sdk.Modules.Routing;
using DockCore.Sdk.Sdui.Models;
using DockCore.Shared;
using DockCore.Shared.Errors;
using DockCore.Shared.Transport;
using DockCore.Shared.Transport.Errors;
using DockCore.Shared.Transport.Methods;
using DockCore.Shared.Validation;
using DockCore.Tests.Fixtures;
using DockCore.Tests.Fixtures.Modules;
using DockCore.Tests.Fixtures.SignalR;
using Microsoft.AspNetCore.Http.Connections.Client;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DockCore.Tests;

/// <summary>Проверяет клиент агента на локальном хабе SignalR.</summary>
public sealed class AgentSignalRTests
{
    private static readonly ModuleId Diagnostics = new ModuleId(Value: "core.diagnostics");
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(seconds: 30);

    /// <summary>При остановке хост ждёт завершения команды до освобождения модуля.</summary>
    [Test]
    public async Task Shutdown_ShouldWaitForCommandCleanupBeforeDisposingModule()
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: Timeout);
        CancellationToken token = timeout.Token;
        await using AgentHubServer server = new AgentHubServer();
        await server.StartAsync(cancellationToken: token);
        HostApplicationBuilder builder = CreateAgentBuilder(server: server);
        builder.Services.AddDockModule<ShutdownTestModule>();
        IHost agent = builder.Build();
        ShutdownTestModule module = agent.Services.GetServices<IDockModule>().OfType<ShutdownTestModule>().Single();
        ModuleRegistry registry = agent.Services.GetRequiredService<ModuleRegistry>();
        IHostApplicationLifetime lifetime = agent.Services.GetRequiredService<IHostApplicationLifetime>();
        Task run = agent.RunAsync(token: token);
        try
        {
            AgentRegistration registration = await server.ReceiveAsync(cancellationToken: token);
            SduiActionRequest request = new SduiActionRequest
            {
                NodeId = registration.NodeId,
                ModuleId = module.Manifest.Id,
                Command = "start",
            };
            ISingleClientProxy client = server.Client(connectionId: registration.ConnectionId);
            Task<AgentResponse> command = client.InvokeAsync<AgentResponse>(
                method: ExecuteActionMethod.Instance.Name, arg1: request, cancellationToken: token);
            await module.Started.WaitAsync(cancellationToken: token);
            lifetime.StopApplication();
            await module.Cleaning.WaitAsync(cancellationToken: token);
            await Assert.ThrowsAsync<IOException>(
                action: async () => await command.WaitAsync(cancellationToken: token));

            // Остановка должна ждать команду, даже если соединение с хабом уже закрыто.
            Task shutdown = registry.StopAsync(cancellationToken: token);
            await Assert.That(value: shutdown.IsCompleted).IsFalse();
            module.FinishCleanup();
            await shutdown;
        }
        finally
        {
            module.FinishCleanup();
            lifetime.StopApplication();
            await run.WaitAsync(cancellationToken: token);
        }

        await Assert.That(value: module.DisposedAfterCleanup).IsTrue();
    }

    /// <summary>Хаб получает сведения об узле, экран по маршруту и результат команды.</summary>
    [Test]
    public async Task ClientResults_ShouldUseRegisteredModulesAndDockCoreContracts()
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: Timeout);
        CancellationToken token = timeout.Token;
        await using AgentHubServer server = new AgentHubServer();
        await server.StartAsync(cancellationToken: token);
        await using DispatchTestModule module = new DispatchTestModule(id: new ModuleId(Value: "test.module"))
        {
            Result = ModuleActionResult.InvalidPayload(reason: "invalid count", fieldName: "count"),
        };
        using IHost agent = CreateAgent(server: server, module: module);
        await agent.StartAsync(cancellationToken: token);
        AgentRegistration registration = await server.ReceiveAsync(cancellationToken: token);
        ModuleHostInfo host = agent.Services.GetRequiredService<ModuleHostInfo>();
        await Assert.That(value: host.NodeId).IsEqualTo(expected: TestNode.Home);
        await Assert.That(value: registration.NodeId).IsEqualTo(expected: host.NodeId);
        await Assert.That(value: registration.Request.Node).IsEqualTo(expected: new NodeInfo
        {
            HostName = host.HostName,
            Platform = host.OperatingSystem.Platform,
            AgentVersion = host.AgentVersion,
            SdkVersion = typeof(IDockModule).Assembly.GetName().Version!,
        });
        IModuleRegistry registry = agent.Services.GetRequiredService<IModuleRegistry>();
        IReadOnlyList<ModuleInfo> modules = registration.Request.Modules;
        await Assert.That(value: modules).IsEquivalentTo(expected: registry.Modules);
        await Assert.That(value: modules.All(predicate: static item => item.State is ModuleState.Running)).IsTrue();
        await Assert.That(value: module.Host).IsSameReferenceAs(expected: host);

        ISingleClientProxy client = server.Client(connectionId: registration.ConnectionId);
        SduiScreenRequest screen = new SduiScreenRequest
        {
            NodeId = host.NodeId,
            ModuleId = module.Manifest.Id,
            Route = ModuleRoute.Parse(
                subPath: "logs/today",
                query: new Dictionary<string, string>(comparer: StringComparer.Ordinal) { ["tail"] = "10" }
            ),
        };
        AgentResponse rendered = await client.InvokeAsync<AgentResponse>(
            method: GetModuleScreenMethod.Instance.Name, arg1: screen, cancellationToken: token);
        ModuleActionSuccessResult success = (ModuleActionSuccessResult)rendered.Result;
        await Assert.That(value: success.Screen.ScreenId).IsEqualTo(expected: DispatchTestModule.Screen.ScreenId);
        await Assert.That(value: module.RenderContext!.Route).IsEqualTo(expected: screen.Route);

        SduiActionRequest action = new SduiActionRequest
        {
            NodeId = host.NodeId,
            ModuleId = module.Manifest.Id,
            Command = "start",
            Payload = new JsonObject { ["count"] = -1 },
        };
        AgentResponse executed = await client.InvokeAsync<AgentResponse>(
            method: ExecuteActionMethod.Instance.Name, arg1: action, cancellationToken: token);
        ModuleActionFailedResult failure = (ModuleActionFailedResult)executed.Result;
        await Assert.That(value: failure.Error)
            .IsEqualTo(expected: new InvalidPayloadError { Reason = "invalid count", FieldName = "count" });
        await Assert.That(value: module.ActionContext!.Payload!["count"]!.GetValue<int>()).IsEqualTo(expected: -1);

        NodeId otherNode = TestNode.Other;
        AgentResponse rejected = await client.InvokeAsync<AgentResponse>(
            method: ExecuteActionMethod.Instance.Name,
            arg1: action with { NodeId = otherNode },
            cancellationToken: token
        );
        await Assert.That(value: ((ModuleActionFailedResult)rejected.Result).Error)
            .IsEqualTo(expected: new NodeMismatchError { NodeId = otherNode });
        await Assert.That(value: module.Calls).IsEqualTo(expected: 2);
        await agent.StopAsync(cancellationToken: token);
    }

    /// <summary>Сбой одного модуля виден хабу и не блокирует запросы к работающему модулю.</summary>
    [Test]
    public async Task FailedModule_ShouldRegisterFaultedAndRejectBothRequests()
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: Timeout);
        CancellationToken token = timeout.Token;
        await using AgentHubServer server = new AgentHubServer();
        await server.StartAsync(cancellationToken: token);
        await using DispatchTestModule module = new DispatchTestModule(id: new ModuleId(Value: "broken"))
        {
            InitializationError = new InvalidOperationException(message: "private details"),
        };
        using IHost agent = CreateAgent(server: server, module: module);
        await agent.StartAsync(cancellationToken: token);
        AgentRegistration registration = await server.ReceiveAsync(cancellationToken: token);
        IReadOnlyList<ModuleInfo> modules = registration.Request.Modules;
        await Assert.That(value: modules[0]).IsEqualTo(expected: new ModuleInfo
        {
            Manifest = module.Manifest,
            State = ModuleState.Faulted,
        });
        await Assert.That(value: modules[1].Manifest.Id).IsEqualTo(expected: Diagnostics);
        await Assert.That(value: modules[1].State).IsEqualTo(expected: ModuleState.Running);

        NodeId node = registration.NodeId;
        ISingleClientProxy client = server.Client(connectionId: registration.ConnectionId);
        SduiScreenRequest screen = new SduiScreenRequest { NodeId = node, ModuleId = module.Manifest.Id };
        SduiActionRequest action = new SduiActionRequest
        {
            NodeId = node,
            ModuleId = module.Manifest.Id,
            Command = "go",
        };
        AgentResponse rendered = await client.InvokeAsync<AgentResponse>(
            method: GetModuleScreenMethod.Instance.Name, arg1: screen, cancellationToken: token);
        AgentResponse executed = await client.InvokeAsync<AgentResponse>(
            method: ExecuteActionMethod.Instance.Name, arg1: action, cancellationToken: token);
        ModuleUnavailableError expected = new ModuleUnavailableError
        {
            ModuleId = module.Manifest.Id,
            State = ModuleState.Faulted,
        };
        await Assert.That(value: ((ModuleActionFailedResult)rendered.Result).Error).IsEqualTo(expected: expected);
        await Assert.That(value: ((ModuleActionFailedResult)executed.Result).Error).IsEqualTo(expected: expected);
        await Assert.That(value: module.Calls).IsZero();

        AgentResponse diagnostics = await client.InvokeAsync<AgentResponse>(
            method: GetModuleScreenMethod.Instance.Name,
            arg1: screen with { ModuleId = Diagnostics },
            cancellationToken: token
        );
        await Assert.That(value: diagnostics.Result).IsTypeOf<ModuleActionSuccessResult>();
        await agent.StopAsync(cancellationToken: token);
    }

    /// <summary>После перезапуска сервера агент повторяет регистрацию и обрабатывает вызовы.</summary>
    [Test]
    public async Task ServerRestart_ShouldRegisterNewConnectionAndKeepHandlers()
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: Timeout);
        CancellationToken token = timeout.Token;
        await using AgentHubServer server = new AgentHubServer();
        await server.StartAsync(cancellationToken: token);
        using IHost agent = CreateAgent(server: server);
        await agent.StartAsync(cancellationToken: token);
        AgentRegistration first = await server.ReceiveAsync(cancellationToken: token);

        await server.StopAsync();
        await server.StartAsync(cancellationToken: token);
        AgentRegistration second = await server.ReceiveAsync(cancellationToken: token);
        await Assert.That(value: String.Equals(
            a: first.ConnectionId, b: second.ConnectionId, comparisonType: StringComparison.Ordinal)).IsFalse();
        await Assert.That(value: second.NodeId).IsEqualTo(expected: first.NodeId);
        await Assert.That(value: second.Request.Node).IsEqualTo(expected: first.Request.Node);
        await Assert.That(value: second.Request.Modules).IsEquivalentTo(expected: first.Request.Modules);

        NodeId node = second.NodeId;
        AgentResponse response = await server.Client(connectionId: second.ConnectionId).InvokeAsync<AgentResponse>(
            method: GetModuleScreenMethod.Instance.Name,
            arg1: new SduiScreenRequest { NodeId = node, ModuleId = Diagnostics },
            cancellationToken: token
        );
        ModuleActionSuccessResult success = (ModuleActionSuccessResult)response.Result;
        await Assert.That(value: success.Screen.ScreenId).IsEqualTo(expected: $"node.{node}.{Diagnostics}");
        await agent.StopAsync(cancellationToken: token);
    }

    /// <summary>После обрыва агент регистрирует тот же узел на новом соединении.</summary>
    [Test]
    [Arguments(values: [false])]
    [Arguments(values: [true])]
    public async Task BrokenTransport_ShouldRegisterSameNodeOnNewConnection(bool duringRegistration)
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: Timeout);
        CancellationToken token = timeout.Token;
        await using AgentHubServer server = new AgentHubServer();
        await server.StartAsync(cancellationToken: token);
        server.HoldRegistration = duringRegistration;
        RetryClock clock = new RetryClock();
        using IHost agent = CreateAgent(server: server, clock: clock);
        await agent.StartAsync(cancellationToken: token);
        AgentRegistration first = await server.ReceiveAsync(cancellationToken: token);
        if (!duringRegistration)
        {
            await server.Client(connectionId: first.ConnectionId).InvokeAsync<AgentResponse>(
                method: GetModuleScreenMethod.Instance.Name,
                arg1: new SduiScreenRequest { NodeId = first.NodeId, ModuleId = Diagnostics },
                cancellationToken: token
            );
        }

        server.HoldRegistration = false;
        first.Transport.Abort();
        if (duringRegistration)
        {
            TimeSpan delay = await clock.WaitForRetryAsync(cancellationToken: token);
            clock.Advance(delta: delay);
        }

        AgentRegistration second = await server.ReceiveAsync(cancellationToken: token);
        await Assert.That(value: String.Equals(
            a: first.ConnectionId, b: second.ConnectionId, comparisonType: StringComparison.Ordinal)).IsFalse();
        await Assert.That(value: second.NodeId).IsEqualTo(expected: first.NodeId);
        await Assert.That(value: second.Request.Node).IsEqualTo(expected: first.Request.Node);
        await Assert.That(value: clock.HasPendingRetry).IsFalse();
        await agent.StopAsync(cancellationToken: token);
    }

    /// <summary>При систематическом отказе в доступе агент повторяет попытки и останавливает хост.</summary>
    [Test]
    [Arguments(values: [HttpStatusCode.Unauthorized, false])]
    [Arguments(values: [HttpStatusCode.Forbidden, false])]
    [Arguments(values: [HttpStatusCode.Forbidden, true])]
    public async Task DeniedAccess_ShouldRetryThenStopHost(HttpStatusCode expected, bool reconnect)
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: Timeout);
        CancellationToken token = timeout.Token;
        await using AgentHubServer server = new AgentHubServer();
        await server.StartAsync(cancellationToken: token);
        RetryClock clock = new RetryClock();
        HostApplicationBuilder builder = CreateAgentBuilder(server: server, clock: clock);
        builder.Configuration["AgentHub:MaxRejectionAttempts"] = "3";
        server.HoldRegistration = false;
        if (expected is HttpStatusCode.Unauthorized)
            builder.Configuration["AgentHub:Token"] = TestNode.Token[..^1] + "0";
        else
            server.ForbidAccess = !reconnect;

        using IHost agent = builder.Build();
        await agent.StartAsync(cancellationToken: token);
        if (reconnect)
        {
            AgentRegistration first = await server.ReceiveAsync(cancellationToken: token);
            await server.Client(connectionId: first.ConnectionId).InvokeAsync<AgentResponse>(
                method: GetModuleScreenMethod.Instance.Name,
                arg1: new SduiScreenRequest { NodeId = first.NodeId, ModuleId = Diagnostics },
                cancellationToken: token
            );
            server.ForbidAccess = true;
            first.Transport.Abort();
        }

        for (int attempt = 1; attempt < 3; attempt++)
        {
            TimeSpan delay = await clock.WaitForRetryAsync(cancellationToken: token);
            clock.Advance(delta: delay);
        }

        await AssertHostStoppedOnRejectionAsync(agent: agent, expected: expected, cancellationToken: token);
        await Assert.That(value: server.PendingRegistrations).IsEqualTo(expected: 0);
        await Assert.That(value: clock.HasPendingRetry).IsFalse();
    }

    /// <summary>Если доступ вернулся до исчерпания попыток, агент успешно подключается.</summary>
    [Test]
    public async Task DeniedAccess_ShouldRecoverBeforeLimit()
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

        TimeSpan firstDelay = await clock.WaitForRetryAsync(cancellationToken: token);
        clock.Advance(delta: firstDelay);
        TimeSpan secondDelay = await clock.WaitForRetryAsync(cancellationToken: token);
        server.ForbidAccess = false;
        clock.Advance(delta: secondDelay);

        AgentRegistration accepted = await server.ReceiveAsync(cancellationToken: token);
        await Assert.That(value: accepted.NodeId).IsEqualTo(expected: TestNode.Home);
        await agent.StopAsync(cancellationToken: token);
    }

    /// <summary>После ротации токена подключение восстанавливается с новыми настройками при перезапуске.</summary>
    [Test]
    public async Task RotatedToken_ShouldRequireAgentRestart()
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: Timeout);
        CancellationToken token = timeout.Token;
        await using AgentHubServer server = new AgentHubServer();
        await server.StartAsync(cancellationToken: token);
        HostApplicationBuilder builder = CreateAgentBuilder(server: server);
        builder.Configuration["AgentHub:MaxRejectionAttempts"] = "1";
        using IHost agent = builder.Build();
        await agent.StartAsync(cancellationToken: token);
        AgentRegistration first = await server.ReceiveAsync(cancellationToken: token);

        string replacement = TestNode.Token[..^1] + "1";
        builder.Configuration["AgentHub:Token"] = replacement;
        await server.StopAsync();
        await server.StartAsync(cancellationToken: token, acceptedToken: replacement);
        await AssertHostStoppedOnRejectionAsync(
            agent: agent,
            expected: HttpStatusCode.Unauthorized,
            cancellationToken: token
        );
        await Assert.That(value: server.PendingRegistrations).IsEqualTo(expected: 0);

        HostApplicationBuilder updated = CreateAgentBuilder(server: server);
        updated.Configuration["AgentHub:Token"] = replacement;
        using IHost restarted = updated.Build();
        await restarted.StartAsync(cancellationToken: token);
        AgentRegistration second = await server.ReceiveAsync(cancellationToken: token);
        await Assert.That(value: second.NodeId).IsEqualTo(expected: first.NodeId);
        await restarted.StopAsync(cancellationToken: token);
    }

    /// <summary>Подмена сертификата не даёт клиенту зарегистрироваться.</summary>
    [Test]
    public async Task WrongCertificate_ShouldRejectServerBeforeRegistration()
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: Timeout);
        CancellationToken token = timeout.Token;
        await using AgentHubServer server = new AgentHubServer();
        await server.StartAsync(cancellationToken: token);
        using AgentHubCertificate other = new AgentHubCertificate();
        HostApplicationBuilder builder = CreateAgentBuilder(server: server);
        builder.Services.Replace(descriptor: ServiceDescriptor.Singleton<IConfigureOptions<HttpConnectionOptions>>(
            implementationInstance: other));
        using IHost agent = builder.Build();
        await using AgentHubConnection connection = agent.Services.GetRequiredService<AgentConnectionFactory>().Create();
        await Assert.ThrowsAsync<HttpRequestException>(
            action: async () => await connection.ConnectAsync(cancellationToken: token));
        await Assert.That(value: server.PendingRegistrations).IsEqualTo(expected: 0);
    }

    /// <summary>Агент переживает недоступность хаба при первом подключении.</summary>
    [Test]
    public async Task OfflineAtStartup_ShouldRetryAfterServerBecomesAvailable()
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: Timeout);
        CancellationToken token = timeout.Token;
        await using AgentHubServer server = new AgentHubServer();
        await server.StartAsync(cancellationToken: token);
        await server.StopAsync();
        RetryClock clock = new RetryClock();
        using IHost agent = CreateAgent(server: server, clock: clock);
        await agent.StartAsync(cancellationToken: token);
        TimeSpan delay = await clock.WaitForRetryAsync(cancellationToken: token);

        await server.StartAsync(cancellationToken: token);
        clock.Advance(delta: delay);
        AgentRegistration registration = await server.ReceiveAsync(cancellationToken: token);
        ModuleInfo diagnostics = registration.Request.Modules.Single();
        await Assert.That(value: diagnostics.Manifest.Id).IsEqualTo(expected: Diagnostics);
        await Assert.That(value: diagnostics.State).IsEqualTo(expected: ModuleState.Running);
        await agent.StopAsync(cancellationToken: token);
    }

    /// <summary>После исчерпания попыток при отказе регистрации агент пишет причины и останавливает хост.</summary>
    [Test]
    [Arguments(values: true)]
    [Arguments(values: false)]
    public async Task RegistrationFailure_ShouldRetryThenStopHost(bool validation)
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: Timeout);
        CancellationToken token = timeout.Token;
        await using AgentHubServer server = new AgentHubServer();
        OperationError error = new AlreadyRegisteredError();
        if (validation)
        {
            error = new ValidationFailedError(errors: [
                new ValidationError(
                    Code: "invalid_platform", Message: "Invalid platform.", PropertyName: "node.platform"),
                new ValidationError(Code: "duplicate", Message: "Duplicate\r\nID."),
            ]);
        }

        server.RegistrationResult = error;
        await server.StartAsync(cancellationToken: token);
        RetryClock clock = new RetryClock();
        HostApplicationBuilder builder = CreateAgentBuilder(server: server, clock: clock);
        builder.Configuration["AgentHub:MaxRejectionAttempts"] = "2";
        AgentHubLog<AgentRejectionMiddleware> log = new AgentHubLog<AgentRejectionMiddleware>();
        builder.Services.AddSingleton<ILogger<AgentRejectionMiddleware>>(implementationInstance: log);
        using IHost agent = builder.Build();
        await agent.StartAsync(cancellationToken: token);

        await server.ReceiveAsync(cancellationToken: token);
        TimeSpan delay = await clock.WaitForRetryAsync(cancellationToken: token);
        clock.Advance(delta: delay);
        await server.ReceiveAsync(cancellationToken: token);

        await AssertHostStoppedOnRejectionAsync(agent: agent, expected: null, cancellationToken: token);

        string rejection = await log.ReadAsync(cancellationToken: token);
        await Assert.That(value: rejection).Contains(expected: error.Code);
        await Assert.That(value: rejection).Contains(expected: error.Message);
        if (validation)
        {
            string first = await log.ReadAsync(cancellationToken: token);
            string second = await log.ReadAsync(cancellationToken: token);
            await Assert.That(value: first).Contains(expected: "node.platform (invalid_platform): Invalid platform.");
            await Assert.That(value: second).Contains(expected: "request (duplicate): Duplicate ID.");
        }

        await Assert.That(value: server.PendingRegistrations).IsZero();
        await Assert.That(value: clock.HasPendingRetry).IsFalse();
    }

    /// <summary>При исключении хаба агент повторяет регистрацию на новом соединении.</summary>
    [Test]
    public async Task HubException_ShouldRetryOnNewConnection()
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: Timeout);
        CancellationToken token = timeout.Token;
        await using AgentHubServer server = new AgentHubServer { ThrowOnRegistration = true };
        await server.StartAsync(cancellationToken: token);
        RetryClock clock = new RetryClock();
        using IHost agent = CreateAgent(server: server, clock: clock);
        await agent.StartAsync(cancellationToken: token);
        AgentRegistration rejected = await server.ReceiveAsync(cancellationToken: token);
        TimeSpan delay = await clock.WaitForRetryAsync(cancellationToken: token);

        server.ThrowOnRegistration = false;
        clock.Advance(delta: delay);
        AgentRegistration accepted = await server.ReceiveAsync(cancellationToken: token);
        await Assert.That(value: accepted.Request.Node).IsEqualTo(expected: rejected.Request.Node);
        await Assert.That(value: String.Equals(
            a: rejected.ConnectionId, b: accepted.ConnectionId, comparisonType: StringComparison.Ordinal)).IsFalse();
        await agent.StopAsync(cancellationToken: token);
    }

    /// <summary>После зависшей регистрации агент получает новый ID и отдаёт экран.</summary>
    [Test]
    [Arguments(values: [null, 15])]
    [Arguments(values: ["00:00:07", 7])]
    public async Task HangingRegistration_ShouldRetryOnNewConnectionAndServeScreen(
        string? configuredTimeout,
        int expectedSeconds)
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: Timeout);
        CancellationToken token = timeout.Token;
        await using AgentHubServer server = new AgentHubServer { HoldRegistration = true };
        await server.StartAsync(cancellationToken: token);
        RetryClock clock = new RetryClock();
        HostApplicationBuilder builder = CreateAgentBuilder(server: server, clock: clock);
        if (configuredTimeout is not null)
            builder.Configuration["AgentHub:RegistrationTimeout"] = configuredTimeout;

        builder.Configuration["AgentHub:UseJitter"] = "false";
        using IHost agent = builder.Build();
        await agent.StartAsync(cancellationToken: token);
        AgentRegistration pending = await server.ReceiveAsync(cancellationToken: token);
        AgentHubOptions options = agent.Services.GetRequiredService<IOptions<AgentHubOptions>>().Value;
        TimeSpan limit = TimeSpan.FromSeconds(seconds: expectedSeconds);
        await Assert.That(value: options.RegistrationTimeout).IsEqualTo(expected: limit);

        clock.Advance(delta: limit - TimeSpan.FromMilliseconds(milliseconds: 1));
        await Assert.That(value: clock.HasPendingRetry).IsFalse();
        server.HoldRegistration = false;
        clock.Advance(delta: TimeSpan.FromMilliseconds(milliseconds: 1));
        TimeSpan delay = await clock.WaitForRetryAsync(cancellationToken: token);
        await Assert.That(value: delay).IsEqualTo(expected: TimeSpan.FromSeconds(seconds: 2));
        clock.Advance(delta: delay);
        AgentRegistration accepted = await server.ReceiveAsync(cancellationToken: token);
        await Assert.That(value: accepted.ConnectionId).IsNotEqualTo(notExpected: pending.ConnectionId);
        await Assert.That(value: accepted.Request.Node).IsEqualTo(expected: pending.Request.Node);

        NodeId node = accepted.NodeId;
        AgentResponse response = await server.Client(connectionId: accepted.ConnectionId).InvokeAsync<AgentResponse>(
            method: GetModuleScreenMethod.Instance.Name,
            arg1: new SduiScreenRequest { NodeId = node, ModuleId = Diagnostics },
            cancellationToken: token
        );
        ModuleActionSuccessResult success = (ModuleActionSuccessResult)response.Result;
        await Assert.That(value: success.Screen.ScreenId).IsEqualTo(expected: $"node.{node}.{Diagnostics}");
        await agent.StopAsync(cancellationToken: token);
    }

    /// <summary>Остановка агента прерывает зависшую регистрацию без новой попытки.</summary>
    [Test]
    public async Task Shutdown_ShouldCancelHangingRegistrationWithoutRetry()
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: Timeout);
        CancellationToken token = timeout.Token;
        await using AgentHubServer server = new AgentHubServer { HoldRegistration = true };
        await server.StartAsync(cancellationToken: token);
        RetryClock clock = new RetryClock();
        using IHost agent = CreateAgent(server: server, clock: clock);
        await agent.StartAsync(cancellationToken: token);
        await server.ReceiveAsync(cancellationToken: token);

        await agent.StopAsync(cancellationToken: token);
        await Assert.That(value: timeout.IsCancellationRequested).IsFalse();
        await Assert.That(value: clock.HasPendingRetry).IsFalse();
        await Assert.That(value: server.PendingRegistrations).IsEqualTo(expected: 0);
    }

    /// <summary>Повторы продолжаются на предельной задержке до успешной регистрации.</summary>
    [Test]
    public async Task RetryDelay_ShouldGrowUntilLimitAndResetAfterRegistration()
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: Timeout);
        CancellationToken token = timeout.Token;
        await using AgentHubServer server = new AgentHubServer { ThrowOnRegistration = true };
        await server.StartAsync(cancellationToken: token);
        RetryClock clock = new RetryClock();
        HostApplicationBuilder builder = CreateAgentBuilder(server: server, clock: clock);
        builder.Configuration["AgentHub:RetryDelay"] = "00:00:02";
        builder.Configuration["AgentHub:MaxRetryDelay"] = "00:00:05";
        builder.Configuration["AgentHub:UseJitter"] = "false";
        using IHost agent = builder.Build();
        await agent.StartAsync(cancellationToken: token);

        int[] seconds = [2, 4, 5, 5, 5, 5, 5];
        for (int i = 0; i < seconds.Length; i++)
        {
            await server.ReceiveAsync(cancellationToken: token);
            TimeSpan delay = await clock.WaitForRetryAsync(cancellationToken: token);
            await Assert.That(value: delay).IsEqualTo(expected: TimeSpan.FromSeconds(seconds: seconds[i]));
            if (i == seconds.Length - 1)
                server.ThrowOnRegistration = false;

            clock.Advance(delta: delay);
        }

        AgentRegistration accepted = await server.ReceiveAsync(cancellationToken: token);
        await server.Client(connectionId: accepted.ConnectionId).InvokeAsync<AgentResponse>(
            method: GetModuleScreenMethod.Instance.Name,
            arg1: new SduiScreenRequest { NodeId = accepted.NodeId, ModuleId = Diagnostics },
            cancellationToken: token
        );

        server.ThrowOnRegistration = true;
        accepted.Transport.Abort();
        await server.ReceiveAsync(cancellationToken: token);
        TimeSpan next = await clock.WaitForRetryAsync(cancellationToken: token);
        await Assert.That(value: next).IsEqualTo(expected: TimeSpan.FromSeconds(seconds: 2));
        await agent.StopAsync(cancellationToken: token);
    }

    /// <summary>Остановка агента прерывает ожидание новой попытки подключения.</summary>
    [Test]
    public async Task Shutdown_ShouldCancelPendingRetry()
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: Timeout);
        CancellationToken token = timeout.Token;
        await using AgentHubServer server = new AgentHubServer { ThrowOnRegistration = true };
        await server.StartAsync(cancellationToken: token);
        RetryClock clock = new RetryClock();
        using IHost agent = CreateAgent(server: server, clock: clock);
        await agent.StartAsync(cancellationToken: token);
        await clock.WaitForRetryAsync(cancellationToken: token);

        await agent.StopAsync(cancellationToken: token);
        await Assert.That(value: timeout.IsCancellationRequested).IsFalse();
    }

    /// <summary>Адрес хаба, таймаут регистрации и задержки проверяются при запуске хоста.</summary>
    [Test]
    [Arguments(values: ["AgentHub:Url", ""])]
    [Arguments(values: ["AgentHub:Url", "/hubs/agent"])]
    [Arguments(values: ["AgentHub:Url", "file:///hubs/agent"])]
    [Arguments(values: ["AgentHub:Url", "http://localhost:5000/hubs/agent"])]
    [Arguments(values: ["AgentHub:Url", "https://user:pass@localhost/hubs/agent"])]
    [Arguments(values: ["AgentHub:RegistrationTimeout", "00:00:00"])]
    [Arguments(values: ["AgentHub:RegistrationTimeout", "00:00:00.009"])]
    [Arguments(values: ["AgentHub:RegistrationTimeout", "1.00:00:00.001"])]
    [Arguments(values: ["AgentHub:RetryDelay", "00:00:00"])]
    [Arguments(values: ["AgentHub:MaxRetryDelay", "00:00:01"])]
    [Arguments(values: ["AgentHub:MaxRetryDelay", "2.00:00:00"])]
    [Arguments(values: ["AgentHub:MaxRejectionAttempts", "0"])]
    public async Task InvalidHubOptions_ShouldFailAtStartup(string key, string value)
    {
        HostApplicationBuilder builder = CreateAgentBuilder();
        builder.Configuration[key] = value;
        using IHost agent = builder.Build();

        OptionsValidationException? error = await Assert.ThrowsAsync<OptionsValidationException>(
            action: async () => await agent.StartAsync(cancellationToken: CancellationToken.None));
        await Assert.That(value: error!.Message).Contains(expected: key);
    }

    private static async Task AssertHostStoppedOnRejectionAsync(
        IHost agent,
        HttpStatusCode? expected,
        CancellationToken cancellationToken)
    {
        AgentHubWorker worker = agent.Services.GetServices<IHostedService>().OfType<AgentHubWorker>().Single();
        AgentHubRejectedException? rejection = await Assert.ThrowsAsync<AgentHubRejectedException>(
            action: async () => await worker.ExecuteTask!.WaitAsync(cancellationToken: cancellationToken)
        );
        await Assert.That(value: rejection!.StatusCode).IsEqualTo(expected: expected);

        IHostApplicationLifetime lifetime = agent.Services.GetRequiredService<IHostApplicationLifetime>();
        TaskCompletionSource stopped = new TaskCompletionSource(
            creationOptions: TaskCreationOptions.RunContinuationsAsynchronously
        );
        using CancellationTokenRegistration registration = lifetime.ApplicationStopping.Register(
            callback: () => stopped.TrySetResult()
        );
        await stopped.Task.WaitAsync(cancellationToken: cancellationToken);
        await Assert.ThrowsAsync<AgentHubRejectedException>(
            action: async () => await agent.StopAsync(cancellationToken: cancellationToken)
        );
    }

    private static IHost CreateAgent(AgentHubServer server, IDockModule? module = null, TimeProvider? clock = null)
        => CreateAgentBuilder(server: server, module: module, clock: clock).Build();

    private static HostApplicationBuilder CreateAgentBuilder(
        AgentHubServer? server = null,
        IDockModule? module = null,
        TimeProvider? clock = null)
    {
        HostApplicationBuilder builder = Host.CreateApplicationBuilder();
        builder.AddDockCoreDefaults();
        builder.Logging.ClearProviders();
        builder.Configuration["AgentHub:Url"] = server?.HubUrl ?? "https://localhost:5001/hubs/agent";
        if (server is not null)
            builder.Services.AddSingleton<IConfigureOptions<HttpConnectionOptions>>(implementationInstance: server.Tls);

        builder.Configuration["AgentHub:Token"] = TestNode.Token;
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
