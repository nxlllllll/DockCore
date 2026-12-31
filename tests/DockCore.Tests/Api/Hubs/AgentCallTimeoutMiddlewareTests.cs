using DockCore.ControlPlane.Api.Hubs.Agents;
using DockCore.ControlPlane.Api.Hubs.Agents.Pipeline;
using DockCore.Sdk.Modules.Results;
using DockCore.Sdk.Results;
using DockCore.Sdk.Sdui.Models;
using DockCore.Sdk.Sdui.Nodes;
using DockCore.Shared.Errors;
using DockCore.Shared.Results;
using DockCore.Tests.Fixtures.Common;
using DockCore.Tests.Fixtures.Hubs;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace DockCore.Tests.Api.Hubs;

/// <summary>Проверяет переопределение и отключение таймаута на уровне описания метода.</summary>
public sealed class AgentCallTimeoutMiddlewareTests
{
    private static readonly ModuleActionSuccessResult CompletedScreen = ModuleActionResult.Success(
        screen: new SduiScreen
        {
            ScreenId = "test",
            Title = "Test",
            Root = new TextNode { Value = "ok" },
        },
        message: "done"
    );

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
        ResolvedAgentCall call = AgentCallFixture.CreateCall(timeout: TimeSpan.FromSeconds(seconds: 3));

        Task<AgentCallResult> task = middleware.InvokeAsync(
            input: call,
            next: new DeferredAgentCallHandler(completion: pending),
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
        ResolvedAgentCall call = AgentCallFixture.CreateCall(timeout: Timeout.InfiniteTimeSpan);

        Task<AgentCallResult> task = middleware.InvokeAsync(
            input: call,
            next: new DeferredAgentCallHandler(completion: pending),
            cancellationToken: CancellationToken.None
        );

        clock.Advance(delta: TimeSpan.FromHours(hours: 1));
        await Assert.That(value: task.IsCompleted).IsFalse();

        pending.SetResult(result: CompletedScreen);
        AgentCallResult result = await task;

        await Assert.That(value: result.Case).IsEqualTo(expected: CompletedScreen);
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
        ResolvedAgentCall call = AgentCallFixture.CreateCall(timeout: null);

        AgentCallResult result = await middleware.InvokeAsync(
            input: call,
            next: new AdvancingAgentCallHandler(
                clock: clock,
                advanceBy: TimeSpan.FromSeconds(seconds: 10),
                result: CompletedScreen
            ),
            cancellationToken: CancellationToken.None
        );

        await Assert.That(value: result.Case).IsEqualTo(expected: CompletedScreen);
    }
}
