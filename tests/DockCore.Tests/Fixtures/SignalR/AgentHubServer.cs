using System.Threading.Channels;
using DockCore.ControlPlane.Api.Authentication;
using DockCore.Shared;
using DockCore.Shared.Results;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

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
