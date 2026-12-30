using System.Threading.Channels;
using DockCore.Shared.Transport.Methods;
using Microsoft.AspNetCore.SignalR.Client;

namespace DockCore.Agent.SignalR;

/// <summary>Обёртка над SignalR-подключением агента, владеющая подписками и отслеживанием закрытия.</summary>
internal sealed class AgentHubConnection : IAsyncDisposable
{
    private readonly HubConnection _connection;
    private readonly List<IDisposable> _subscriptions = [];
    private readonly Channel<Exception?> _closed = Channel.CreateUnbounded<Exception?>(
        options: new UnboundedChannelOptions { SingleReader = true }
    );
    private bool _active;

    /// <summary>Создаёт обёртку поверх настроенного SignalR-подключения.</summary>
    public AgentHubConnection(HubConnection connection)
    {
        _connection = connection;
        _connection.Closed += OnClosedAsync;
    }

    /// <summary>Идентификатор текущего активного подключения SignalR.</summary>
    public string? ConnectionId => _connection.ConnectionId;

    /// <summary>Подписывает обработчик на клиентский метод агента и привязывает его к жизни соединения.</summary>
    public void On<TRequest, TResponse>(
        ClientMethod<TRequest, TResponse> method,
        Func<TRequest, Task<TResponse>> handler
    ) => _subscriptions.Add(item: _connection.On(method: method, handler: handler));

    /// <summary>Открывает соединение с хабом Control Plane.</summary>
    public async Task ConnectAsync(CancellationToken cancellationToken)
    {
        await _connection.StartAsync(cancellationToken: cancellationToken);
        _active = true;
    }

    /// <summary>Вызывает метод хаба Control Plane по его типизированному описанию.</summary>
    public async Task<TResponse> InvokeAsync<TRequest, TResponse>(
        HubMethod<TRequest, TResponse> method,
        TRequest request,
        CancellationToken cancellationToken
    ) => await _connection.InvokeAsync(
        method: method,
        request: request,
        cancellationToken: cancellationToken
    );

    /// <summary>Ожидает закрытия текущего подключения и возвращает причину, если она была.</summary>
    public async Task<Exception?> WaitUntilClosedAsync(CancellationToken cancellationToken)
    {
        if (!_active)
            return null;

        Exception? error = await _closed.Reader.ReadAsync(cancellationToken: cancellationToken);
        _active = false;
        return error;
    }

    /// <summary>Останавливает соединение и дожидается завершения обработчика закрытия.</summary>
    public async Task DisconnectAsync(CancellationToken cancellationToken)
    {
        if (!_active)
            return;

        if (_connection.State != HubConnectionState.Disconnected)
            await _connection.StopAsync(cancellationToken: cancellationToken);

        await _closed.Reader.ReadAsync(cancellationToken: cancellationToken);
        _active = false;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        _connection.Closed -= OnClosedAsync;
        foreach (IDisposable subscription in _subscriptions)
            subscription.Dispose();

        _subscriptions.Clear();
        await _connection.DisposeAsync();
    }

    private Task OnClosedAsync(Exception? error)
    {
        _closed.Writer.TryWrite(item: error);
        return Task.CompletedTask;
    }
}
