using System.Threading.Channels;
using DockCore.Shared;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DockCore.Tests.Fixtures.SignalR;

/// <summary>Локальный сервер SignalR с динамическим портом и поддержкой перезапуска.</summary>
internal sealed class AgentHubServer : IAsyncDisposable
{
    private const string HubPath = "/hubs/agent";
    private readonly Channel<AgentRegistration> _registrations = Channel.CreateUnbounded<AgentRegistration>();
    private WebApplication? _application;
    private string _address = "http://127.0.0.1:0";

    /// <summary>Адрес хаба после запуска сервера.</summary>
    public string HubUrl => _address + HubPath;

    /// <summary>Возвращает ошибку хаба после получения запроса регистрации.</summary>
    public bool RejectRegistrations { get; set; }

    /// <summary>Удерживает вызов регистрации до разрыва соединения.</summary>
    public bool HoldRegistration { get; set; }

    /// <summary>Число регистраций, которые тест ещё не прочитал.</summary>
    public int PendingRegistrations => _registrations.Reader.Count;

    /// <summary>Запускает сервер на новом порту или повторно на прежнем.</summary>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls(urls: [_address]);
        builder.Services.AddSingleton(implementationInstance: this);
        builder.Services.AddSignalR().AddJsonProtocol(
            configure: static options => options.PayloadSerializerOptions.AddDockCoreJsonContracts()
        );

        _application = builder.Build();
        _application.MapHub<TestAgentHub>(pattern: HubPath);
        await _application.StartAsync(cancellationToken: cancellationToken);
        _address = _application.Urls.Single();
    }

    internal async Task RegisterAsync(AgentRegistration registration, CancellationToken cancellationToken)
    {
        bool hold = HoldRegistration;
        await _registrations.Writer.WriteAsync(item: registration, cancellationToken: cancellationToken);
        if (hold)
            await Task.Delay(delay: Timeout.InfiniteTimeSpan, cancellationToken: cancellationToken);

        if (RejectRegistrations)
            throw new HubException(message: "Registration rejected.");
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
        => await StopAsync();
}
