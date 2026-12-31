using DockCore.Agent.Authentication;
using DockCore.Agent.Modules;
using DockCore.Agent.SignalR;
using DockCore.ControlPlane.Api.Hubs.Agents;
using DockCore.ControlPlane.Api.Hubs.Agents.Pipeline;
using DockCore.ControlPlane.Api.Nodes;
using DockCore.ControlPlane.Api.Nodes.Models;
using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Modules;
using DockCore.Sdk.Modules.Enums;
using DockCore.Sdk.Results;
using DockCore.Shared;
using DockCore.Shared.Results;
using DockCore.Shared.Transport;
using DockCore.Shared.Transport.Methods;
using DockCore.Tests.Fixtures.Common;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.Connections.Client;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DockCore.Tests.Fixtures.SignalR;

/// <summary>Запускает приложение Control Plane с тестовым токеном и сертификатом на свободном порту.</summary>
internal sealed class ControlPlaneServer : IAsyncDisposable
{
    private readonly WebApplication _app;
    private readonly ServiceProvider? _agentServices;

    /// <summary>Собирает API с его штатными маршрутами, политиками и фильтрами.</summary>
    public ControlPlaneServer(TimeProvider? clock = null, string? requestTimeout = null)
    {
        WebApplicationBuilder builder = SignalRTestHost.CreateBuilder(tls: Tls);
        if (requestTimeout is not null)
            builder.Configuration["AgentClient:RequestTimeout"] = requestTimeout;

        builder.Services.AddSingleton<ILogger<AgentHub>>(implementationInstance: Log);
        _app = ControlPlane.Api.Program.BuildApplication(builder: builder);
        if (clock is not null)
        {
            _agentServices = CreateAgentServices(appServices: _app.Services, clock: clock);
            Agents = _agentServices.GetRequiredService<IAgentClient>();
        }
        else
        {
            Agents = _app.Services.GetRequiredService<IAgentClient>();
        }
    }

    /// <summary>Настройки доверия к локальному серверу.</summary>
    public AgentHubCertificate Tls { get; } = new AgentHubCertificate();

    /// <summary>Журнал подключений хаба.</summary>
    public AgentHubLog<AgentHub> Log { get; } = new AgentHubLog<AgentHub>();

    /// <summary>Реестр запущенного приложения.</summary>
    public INodeRegistry Registry => _app.Services.GetRequiredService<INodeRegistry>();

    /// <summary>Клиент Control Plane с независимыми от транспорта часами для проверки RTT.</summary>
    public IAgentClient Agents { get; }

    /// <summary>Публичный маршрут регистрации агента.</summary>
    public string HubUrl => _app.Urls.Single() + "/hubs/agent";

    /// <summary>Запускает HTTPS-сервер.</summary>
    public async Task StartAsync(CancellationToken cancellationToken)
        => await _app.StartAsync(cancellationToken: cancellationToken);

    /// <summary>Собирает агент с тестовым токеном и доверием к сертификату этого хаба.</summary>
    public IHost CreateAgent(IDockModule? module = null)
    {
        HostApplicationBuilder builder = Host.CreateApplicationBuilder();
        builder.AddDockCoreDefaults();
        builder.Logging.ClearProviders();
        builder.Configuration["AgentHub:Url"] = HubUrl;
        builder.Configuration["AgentHub:Token"] = TestNode.Token;
        builder.Services.AddSingleton<IConfigureOptions<HttpConnectionOptions>>(implementationInstance: Tls);
        builder.Services.AddNodeCredentials();
        if (module is not null)
            builder.Services.AddSingleton(implementationInstance: module);

        builder.Services.AddDockCoreModules();
        builder.Services.AddAgentSignalR(configuration: builder.Configuration);
        return builder.Build();
    }

    /// <summary>Создаёт клиент для прямого вызова методов хаба.</summary>
    public HubConnection CreateClient(string? token = TestNode.Token)
    {
        HubConnectionBuilder builder = new HubConnectionBuilder();
        builder.WithUrl(url: HubUrl, configureHttpConnection: options =>
        {
            Tls.Configure(options: options);
            options.AccessTokenProvider = () => Task.FromResult(result: token);
        });
        builder.AddJsonProtocol(
            configure: static options => options.PayloadSerializerOptions.AddDockCoreJsonContracts()
        );
        return builder.Build();
    }

    /// <summary>Запускает клиент, регистрирует узел и возвращает активное подключение в реестре.</summary>
    public async Task<NodeConnection> RegisterClientAsync(
        HubConnection client,
        CancellationToken cancellationToken,
        NodeId? nodeId = null)
    {
        await client.StartAsync(cancellationToken: cancellationToken);
        RegisterNodeResult registered = await client.InvokeAsync<RegisterNodeResult>(
            methodName: RegisterNodeMethod.Instance.Name,
            arg1: new RegisterNodeRequest
            {
                Node = new NodeInfo
                {
                    HostName = "HOME-PC",
                    Platform = ModulePlatforms.Linux,
                    AgentVersion = new Version(major: 1, minor: 0, build: 0, revision: 0),
                    SdkVersion = new Version(major: 1, minor: 0, build: 0, revision: 0),
                },
                Modules = [],
            },
            cancellationToken: cancellationToken
        );
        if (!registered.IsSuccess)
            throw new InvalidOperationException(message: "Test client registration failed.");

        return await WaitForConnectionAsync(
            nodeId: nodeId ?? TestNode.Home,
            cancellationToken: cancellationToken
        );
    }

    /// <summary>Ожидает появления активного подключения узла в реестре, при необходимости отличного от прежнего.</summary>
    public async Task<NodeConnection> WaitForConnectionAsync(
        NodeId nodeId,
        CancellationToken cancellationToken,
        ConnectionId? excludedId = null)
    {
        while (true)
        {
            RegisteredNode? node = Registry.Find(nodeId: nodeId);
            if (node?.Connection is { } connection && connection.Id != excludedId)
                return connection;

            await Log.ReadAsync(cancellationToken: cancellationToken);
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_agentServices is not null)
            await _agentServices.DisposeAsync();

        using AgentHubCertificate tls = Tls;
        await using WebApplication app = _app;
        await app.StopAsync(cancellationToken: new CancellationToken(canceled: true));
    }

    private static ServiceProvider CreateAgentServices(IServiceProvider appServices, TimeProvider clock)
    {
        ServiceCollection services = new ServiceCollection();
        services.AddSingleton(implementationInstance: appServices.GetRequiredService<IHubContext<AgentHub>>());
        services.AddSingleton(implementationInstance: appServices.GetRequiredService<INodeRegistry>());
        services.AddSingleton(implementationInstance: appServices.GetRequiredService<IOptions<AgentClientOptions>>());
        services.AddSingleton(
            implementationInstance: appServices.GetRequiredService<ILogger<AgentCallExceptionMiddleware>>()
        );
        services.AddSingleton(implementationInstance: clock);
        services.AddAgentPipeline();
        services.AddSingleton<IAgentClient, AgentClient>();
        return services.BuildServiceProvider();
    }
}
