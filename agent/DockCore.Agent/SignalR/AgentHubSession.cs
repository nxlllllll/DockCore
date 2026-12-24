using DockCore.Shared.Transport;
using Microsoft.AspNetCore.SignalR.Client;
using Polly;
using ZLogger;

namespace DockCore.Agent.SignalR;

/// <summary>Регистрирует узел при подключении и после каждого восстановления связи.</summary>
internal sealed class AgentHubSession(
    HubConnection connection,
    NodeRegistrationFactory registrations,
    ResiliencePipeline retry,
    ResiliencePipeline registrationTimeout,
    ILogger logger)
{
    private readonly AsyncSignal _connectionChanged = new AsyncSignal();
    private string? _registeredConnectionId;

    /// <summary>Последовательно обрабатывает первый запуск, восстановление и закрытие связи.</summary>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        connection.Reconnected += OnReconnectedAsync;
        connection.Closed += OnClosedAsync;
        try
        {
            do
            {
                await retry.ExecuteAsync(
                    callback: EnsureRegisteredAsync,
                    cancellationToken: cancellationToken
                );
                await _connectionChanged.WaitAsync(cancellationToken: cancellationToken);
            }
            while (!cancellationToken.IsCancellationRequested);
        }
        finally
        {
            connection.Reconnected -= OnReconnectedAsync;
            connection.Closed -= OnClosedAsync;
        }
    }

    private async ValueTask EnsureRegisteredAsync(CancellationToken cancellationToken)
    {
        if (connection.State == HubConnectionState.Disconnected)
            await connection.StartAsync(cancellationToken: cancellationToken);

        // Уведомления SignalR могут прийти в обратном порядке. Проверяем само соединение.
        if (connection.State != HubConnectionState.Connected || connection.ConnectionId is not { } id)
            return;

        if (String.Equals(a: id, b: _registeredConnectionId, comparisonType: StringComparison.Ordinal))
            return;

        RegisterNodeRequest request = registrations.Create();
        try
        {
            await registrationTimeout.ExecuteAsync(
                callback: RegisterNodeAsync,
                state: request,
                cancellationToken: cancellationToken
            );
        }
        catch
        {
            // При отказе или таймауте закрываем соединение с исходным токеном остановки агента.
            if (IsCurrentConnection(connectionId: id))
                await connection.StopAsync(cancellationToken: cancellationToken);

            throw;
        }

        if (!IsCurrentConnection(connectionId: id))
            return;

        _registeredConnectionId = id;
        logger.ZLogInformation(
            message: $"Registered node {request.Node.NodeId} with {request.Modules.Count} modules."
        );
    }

    private async ValueTask RegisterNodeAsync(
        RegisterNodeRequest request,
        CancellationToken cancellationToken
    ) => await connection.InvokeAsync(
        methodName: AgentHubMethods.RegisterNode,
        arg1: request,
        cancellationToken: cancellationToken
    );

    private bool IsCurrentConnection(string connectionId)
        => connection.State == HubConnectionState.Connected && String.Equals(
            a: connection.ConnectionId,
            b: connectionId,
            comparisonType: StringComparison.Ordinal
        );

    private Task OnReconnectedAsync(string? connectionId)
    {
        _connectionChanged.Set();
        return Task.CompletedTask;
    }

    private Task OnClosedAsync(Exception? error)
    {
        if (error is not null)
            logger.ZLogWarning(exception: error, message: $"Agent hub connection closed.");

        _connectionChanged.Set();
        return Task.CompletedTask;
    }
}
