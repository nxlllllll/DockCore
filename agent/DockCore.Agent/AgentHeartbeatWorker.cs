using DockCore.Sdk;
using ZLogger;

namespace DockCore.Agent;

internal sealed class AgentHeartbeatWorker(
    ILogger<AgentHeartbeatWorker> logger,
    TimeProvider timeProvider
) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.ZLogInformation(message: $"DockCore.Agent started (SDUI {SduiContract.Version}) at {timeProvider.GetUtcNow()}");

        using PeriodicTimer timer = new PeriodicTimer(
            period: TimeSpan.FromSeconds(seconds: 30),
            timeProvider: timeProvider
        );

        while (await timer.WaitForNextTickAsync(cancellationToken: stoppingToken))
            logger.ZLogDebug(message: $"DockCore.Agent heartbeat at {timeProvider.GetUtcNow()}");
    }
}
