using System.Threading.Channels;
using DockCore.Agent.Modules;
using DockCore.Agent.SignalR;
using DockCore.Sdk.Modules.Models;
using DockCore.Tests.Fixtures.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Retry;

namespace DockCore.Tests;

/// <summary>Проверяет порядок регистрации при двух быстрых восстановлениях связи.</summary>
public sealed class AgentHubSessionTests
{
    /// <summary>Позднее событие B не теряет и не дублирует регистрацию C.</summary>
    [Test]
    [Arguments(values: [false])]
    [Arguments(values: [true])]
    public async Task DelayedReconnect_ShouldRegisterCurrentConnectionOnce(bool registeredBeforeDelayEnds)
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: TimeSpan.FromSeconds(seconds: 15));
        CancellationToken token = timeout.Token;
        await using AgentHubServer server = new AgentHubServer();
        await server.StartAsync(cancellationToken: token);
        AgentHubOptions options = new AgentHubOptions { Url = new Uri(uriString: server.HubUrl) };
        AgentConnectionFactory factory = new AgentConnectionFactory(settings: Options.Create(options: options));
        await using HubConnection connection = factory.Create();
        ModuleHostInfo host = ModuleHostInfoFactory.Create();
        ModuleRegistry registry = new ModuleRegistry(
            host: host,
            modules: [],
            logger: NullLogger<ModuleRegistry>.Instance
        );
        await registry.StartAsync(cancellationToken: token);

        // Первый подписчик задерживает B до входа в обработчик сессии, последний фиксирует порядок доставки.
        using ManualResetEventSlim releaseB = new ManualResetEventSlim();
        TaskCompletionSource<string?> pendingB = new TaskCompletionSource<string?>(
            creationOptions: TaskCreationOptions.RunContinuationsAsynchronously);
        Channel<string?> delivered = Channel.CreateUnbounded<string?>();
        connection.Reconnected += id =>
        {
            if (pendingB.TrySetResult(result: id))
                releaseB.Wait(cancellationToken: token);

            return Task.CompletedTask;
        };

        // Останавливаем читателя после каждой попытки, пока тест не разрешит обработать уведомления.
        Channel<bool> finished = Channel.CreateUnbounded<bool>();
        Channel<bool> resume = Channel.CreateUnbounded<bool>();
        RetryStrategyOptions gate = new RetryStrategyOptions
        {
            ShouldHandle = async args =>
            {
                if (args.Outcome.Exception is not null)
                    return false;

                finished.Writer.TryWrite(item: true);
                await resume.Reader.ReadAsync(cancellationToken: token);
                return false;
            },
        };
        AgentHubSession session = new AgentHubSession(
            connection: connection,
            registrations: new NodeRegistrationFactory(host: host, registry: registry),
            retry: new ResiliencePipelineBuilder().AddRetry(options: gate).Build(),
            registrationTimeout: ResiliencePipeline.Empty,
            logger: NullLogger.Instance
        );
        Task running = session.RunAsync(cancellationToken: token);
        connection.Reconnected += id =>
        {
            delivered.Writer.TryWrite(item: id);
            return Task.CompletedTask;
        };

        try
        {
            AgentRegistration first = await server.ReceiveAsync(cancellationToken: token);
            await finished.Reader.ReadAsync(cancellationToken: token);
            first.Transport.Abort();
            string? b = await pendingB.Task.WaitAsync(cancellationToken: token);
            await connection.SendAsync(methodName: nameof(TestAgentHub.AbortTransport), cancellationToken: token);
            string? c = await delivered.Reader.ReadAsync(cancellationToken: token);
            await Assert.That(value: c).IsEqualTo(expected: connection.ConnectionId);
            await Assert.That(value: c).IsNotEqualTo(notExpected: b);

            if (registeredBeforeDelayEnds)
            {
                resume.Writer.TryWrite(item: true);
                await finished.Reader.ReadAsync(cancellationToken: token);
            }

            releaseB.Set();
            await Assert.That(value: await delivered.Reader.ReadAsync(cancellationToken: token)).IsEqualTo(expected: b);
            resume.Writer.TryWrite(item: true);
            AgentRegistration current = await server.ReceiveAsync(cancellationToken: token);
            await Assert.That(value: current.ConnectionId).IsEqualTo(expected: c);
            await finished.Reader.ReadAsync(cancellationToken: token);
            await Assert.That(value: server.PendingRegistrations).IsEqualTo(expected: 0);
        }
        finally
        {
            releaseB.Set();
            await timeout.CancelAsync();
            try
            {
                await running;
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
            }
        }
    }
}
