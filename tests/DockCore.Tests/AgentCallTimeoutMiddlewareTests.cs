using DockCore.ControlPlane.Api.Hubs.Agents;
using DockCore.ControlPlane.Api.Hubs.Agents.Pipeline;
using DockCore.ControlPlane.Api.Nodes.Models;
using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Modules.Results;
using DockCore.Sdk.Modules.Routing;
using DockCore.Sdk.Results;
using DockCore.Sdk.Sdui.Models;
using DockCore.Sdk.Sdui.Nodes;
using DockCore.Shared.Errors;
using DockCore.Shared.Pipelines;
using DockCore.Shared.Results;
using DockCore.Shared.Transport;
using DockCore.Shared.Transport.Methods;
using DockCore.Tests.Fixtures;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace DockCore.Tests;

/// <summary>Проверяет переопределение и отключение таймаута на уровне описания метода.</summary>
public sealed class AgentCallTimeoutMiddlewareTests
{
    private static readonly SduiScreenRequest Screen = new SduiScreenRequest
    {
        NodeId = TestNode.Home,
        ModuleId = new ModuleId(Value: "core.diagnostics"),
        Route = ModuleRoute.Parse(subPath: ""),
    };

    /// <summary>Таймаут, заданный на методе, переопределяет общий таймаут клиента.</summary>
    [Test]
    public async Task MethodTimeout_ShouldOverrideDefaultClientTimeout()
    {
        FakeTimeProvider clock = new FakeTimeProvider();
        AgentCallTimeoutMiddleware middleware = new AgentCallTimeoutMiddleware(
            options: Options.Create(options: new AgentClientOptions
            {
                RequestTimeout = TimeSpan.FromSeconds(seconds: 15),
            }),
            timeProvider: clock
        );
        TaskCompletionSource<AgentCallResult> pending = new TaskCompletionSource<AgentCallResult>(
            creationOptions: TaskCreationOptions.RunContinuationsAsynchronously
        );
        ResolvedAgentCall call = CreateCall(timeout: TimeSpan.FromSeconds(seconds: 3));

        Task<AgentCallResult> task = middleware.InvokeAsync(
            input: call,
            next: new DeferredHandler(completion: pending),
            cancellationToken: CancellationToken.None
        );

        clock.Advance(delta: TimeSpan.FromSeconds(seconds: 3));
        AgentCallResult result = await task;

        await Assert.That(value: result.Case).IsEqualTo(
            expected: new AgentTimeoutError { NodeId = TestNode.Home }
        );
    }

    /// <summary>Бесконечный таймаут метода не прерывает длительную операцию по общему лимиту.</summary>
    [Test]
    public async Task InfiniteMethodTimeout_ShouldBypassDefaultClientTimeout()
    {
        FakeTimeProvider clock = new FakeTimeProvider();
        AgentCallTimeoutMiddleware middleware = new AgentCallTimeoutMiddleware(
            options: Options.Create(options: new AgentClientOptions
            {
                RequestTimeout = TimeSpan.FromSeconds(seconds: 5),
            }),
            timeProvider: clock
        );
        TaskCompletionSource<AgentCallResult> pending = new TaskCompletionSource<AgentCallResult>(
            creationOptions: TaskCreationOptions.RunContinuationsAsynchronously
        );
        ResolvedAgentCall call = CreateCall(timeout: Timeout.InfiniteTimeSpan);

        Task<AgentCallResult> task = middleware.InvokeAsync(
            input: call,
            next: new DeferredHandler(completion: pending),
            cancellationToken: CancellationToken.None
        );

        clock.Advance(delta: TimeSpan.FromHours(hours: 1));
        await Assert.That(value: task.IsCompleted).IsFalse();

        ModuleActionSuccessResult expected = ModuleActionResult.Success(
            screen: new SduiScreen
            {
                ScreenId = "test",
                Title = "Test",
                Root = new TextNode { Value = "ok" },
            },
            message: "done"
        );
        pending.SetResult(result: expected);
        AgentCallResult result = await task;

        await Assert.That(value: result.Case).IsEqualTo(expected: expected);
    }

    /// <summary>Если таймаут истёк уже после завершения внутреннего звена, готовый результат не отбрасывается.</summary>
    [Test]
    public async Task TimeoutAfterNextCompletes_ShouldReturnCompletedResult()
    {
        FakeTimeProvider clock = new FakeTimeProvider();
        AgentCallTimeoutMiddleware middleware = new AgentCallTimeoutMiddleware(
            options: Options.Create(options: new AgentClientOptions
            {
                RequestTimeout = TimeSpan.FromSeconds(seconds: 5),
            }),
            timeProvider: clock
        );
        ModuleActionSuccessResult expected = ModuleActionResult.Success(
            screen: new SduiScreen
            {
                ScreenId = "test",
                Title = "Test",
                Root = new TextNode { Value = "ok" },
            },
            message: "done"
        );
        ResolvedAgentCall call = CreateCall(timeout: null);

        AgentCallResult result = await middleware.InvokeAsync(
            input: call,
            next: new AdvancingHandler(
                clock: clock,
                advanceBy: TimeSpan.FromSeconds(seconds: 10),
                result: expected
            ),
            cancellationToken: CancellationToken.None
        );

        await Assert.That(value: result.Case).IsEqualTo(expected: expected);
    }

    private static ResolvedAgentCall CreateCall(TimeSpan? timeout)
    {
        AgentCallRequest request = AgentCallRequest.Create(
            method: new CustomTimeoutMethod(timeout: timeout),
            request: Screen
        );
        NodeConnection connection = new NodeConnection
        {
            Id = new ConnectionId(Value: "conn-1"),
            RegisteredAt = DateTimeOffset.UnixEpoch,
        };
        return new ResolvedAgentCall(
            Request: request,
            Connection: connection,
            Client: null!
        );
    }

    private sealed class CustomTimeoutMethod(TimeSpan? timeout)
        : ClientMethod<SduiScreenRequest, AgentResponse>
    {
        public override string Name => "CustomTimeout";

        public override TimeSpan? Timeout => timeout;
    }

    private sealed class DeferredHandler(TaskCompletionSource<AgentCallResult> completion)
        : IRequestHandler<ResolvedAgentCall, AgentCallResult>
    {
        public async Task<AgentCallResult> HandleAsync(
            ResolvedAgentCall input,
            CancellationToken cancellationToken)
        {
            return await completion.Task.WaitAsync(cancellationToken: cancellationToken);
        }
    }

    private sealed class AdvancingHandler(
        FakeTimeProvider clock,
        TimeSpan advanceBy,
        AgentCallResult result
    ) : IRequestHandler<ResolvedAgentCall, AgentCallResult>
    {
        public Task<AgentCallResult> HandleAsync(
            ResolvedAgentCall input,
            CancellationToken cancellationToken)
        {
            clock.Advance(delta: advanceBy);
            return Task.FromResult(result: result);
        }
    }
}
