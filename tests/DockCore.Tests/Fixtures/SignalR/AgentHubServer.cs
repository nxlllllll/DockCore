using System.Threading.Channels;
using DockCore.Agent.Authentication;
using DockCore.Agent.Modules;
using DockCore.Agent.SignalR;
using DockCore.ControlPlane.Api.Authentication;
using DockCore.Sdk.Modules;
using DockCore.Shared;
using DockCore.Shared.Results;
using DockCore.Tests.Fixtures.Common;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.Connections.Client;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DockCore.Tests.Fixtures.SignalR;

/// <summary>Локальный сервер SignalR с динамическим портом и поддержкой перезапуска.</summary>
internal sealed class AgentHubServer : IAsyncDisposable
{
    private const string HubPath = "/hubs/agent";
    private readonly Channel<AgentRegistration> _registrations = Channel.CreateUnbounded<AgentRegistration>();
    private WebApplication? _application;
    private string _address = SignalRTestHost.Address;

    /// <summary>Настройки TLS для этого теста.</summary>
    public AgentHubCertificate Tls { get; } = new AgentHubCertificate();

    /// <summary>Запрещает доступ уже аутентифицированным агентам.</summary>
    public bool ForbidAccess { get; set; }

    /// <summary>Адрес хаба после запуска сервера.</summary>
    public string HubUrl => _address + HubPath;

    /// <summary>Имитирует сбой хаба до получения результата регистрации.</summary>
    public bool ThrowOnRegistration { get; set; }

    /// <summary>Ответ на завершившийся без исключений вызов регистрации.</summary>
    public RegisterNodeResult RegistrationResult { get; set; } = new NodeRegistered();

    /// <summary>Удерживает вызов регистрации до разрыва соединения.</summary>
    public bool HoldRegistration { get; set; }

    /// <summary>Число регистраций, которые тест ещё не прочитал.</summary>
    public int PendingRegistrations => _registrations.Reader.Count;

    /// <summary>Запускает сервер на новом порту или повторно на прежнем.</summary>
    public async Task StartAsync(CancellationToken cancellationToken, string acceptedToken = TestNode.Token)
    {
        WebApplicationBuilder builder = SignalRTestHost.CreateBuilder(
            tls: Tls,
            address: _address,
            acceptedToken: acceptedToken
        );
        builder.Services.AddNodeAuthentication(configuration: builder.Configuration);
        builder.Services.AddSingleton(implementationInstance: this);
        builder.Services.AddSignalR().AddJsonProtocol(
            configure: static options => options.PayloadSerializerOptions.AddDockCoreJsonContracts()
        );

        _application = builder.Build();
        _application.MapHub<TestAgentHub>(pattern: HubPath)
            .RequireAuthorization(policyNames: [NodeAuthenticationDefaults.Policy])
            .RequireAuthorization(configurePolicy: policy => policy.RequireAssertion(handler: _ => !ForbidAccess));
        await _application.StartAsync(cancellationToken: cancellationToken);
        _address = _application.Urls.Single();
    }

    internal async Task RegisterAsync(AgentRegistration registration, CancellationToken cancellationToken)
    {
        bool hold = HoldRegistration;
        await _registrations.Writer.WriteAsync(item: registration, cancellationToken: cancellationToken);
        if (hold)
            await Task.Delay(delay: Timeout.InfiniteTimeSpan, cancellationToken: cancellationToken);

        if (ThrowOnRegistration)
            throw new HubException(message: "Registration failed.");
    }

    /// <summary>Ожидает следующую регистрацию без опроса состояния клиента.</summary>
    public async Task<AgentRegistration> ReceiveAsync(CancellationToken cancellationToken)
        => await _registrations.Reader.ReadAsync(cancellationToken: cancellationToken);

    /// <summary>Выбирает единственное соединение для вызова с результатом.</summary>
    public ISingleClientProxy Client(string connectionId)
    {
        WebApplication app = _application ?? throw new InvalidOperationException(message: "Server is offline.");
        return app.Services.GetRequiredService<IHubContext<TestAgentHub>>().Clients.Client(connectionId: connectionId);
    }

    /// <summary>Собирает хост агента, настроенный на подключение к этому хабу.</summary>
    public IHost CreateAgent(IDockModule? module = null, TimeProvider? clock = null)
        => CreateAgentBuilder(module: module, clock: clock).Build();

    /// <summary>Создаёт билдер хоста агента с тестовым токеном и доверием к сертификату хаба.</summary>
    public HostApplicationBuilder CreateAgentBuilder(IDockModule? module = null, TimeProvider? clock = null)
        => CreateAgentBuilder(server: this, module: module, clock: clock);

    /// <summary>Создаёт билдер хоста агента с необязательной привязкой к запущенному тестовому хабу.</summary>
    public static HostApplicationBuilder CreateAgentBuilder(
        AgentHubServer? server,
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

    /// <summary>Обрывает активные соединения и освобождает порт.</summary>
    public async Task StopAsync()
    {
        if (_application is null)
            return;

        await using WebApplication app = _application;
        _application = null;
        await app.StopAsync(cancellationToken: new CancellationToken(canceled: true));
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        using AgentHubCertificate tls = Tls;
        await StopAsync();
    }
}
