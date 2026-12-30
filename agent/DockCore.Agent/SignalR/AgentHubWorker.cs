using DockCore.Shared.Pipelines;
using DockCore.Shared.Results;
using ZLogger;

namespace DockCore.Agent.SignalR;

internal sealed class AgentHubWorker(
    AgentConnectionFactory connections,
    IRequestHandler<AgentHubConnection, RegisterNodeResult> connectPipeline,
    ILogger<AgentHubWorker> logger
) : BackgroundService
{
    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using AgentHubConnection connection = connections.Create();

        while (!stoppingToken.IsCancellationRequested)
        {
            await connectPipeline.HandleAsync(input: connection, cancellationToken: stoppingToken);
            Exception? closeError = await connection.WaitUntilClosedAsync(cancellationToken: stoppingToken);
            if (closeError is not null)
                logger.ZLogWarning(exception: closeError, message: $"Agent hub connection closed.");
        }
    }
}
