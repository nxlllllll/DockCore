using DockCore.Agent.Modules;
using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Modules;
using DockCore.Shared.Transport;
using DockCore.Tests.Fixtures.Common;
using DockCore.Tests.Fixtures.Modules;
using Microsoft.Extensions.Logging.Abstractions;

namespace DockCore.Tests.Agent.Modules;

/// <summary>Проверяет границы доступа к модулю и ожидание начатых вызовов при остановке.</summary>
public sealed class ModuleLifetimeTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(seconds: 5);

    /// <summary>Каждый вызов освобождает доступ ровно один раз, включая повторный Dispose.</summary>
    [Test]
    public async Task Stop_ShouldWaitForEveryCallAndRejectLateCalls()
    {
        await using DispatchTestModule module = new DispatchTestModule(id: new ModuleId(Value: "first"));
        ModuleRegistry registry = CreateRegistry(modules: [module]);
        await registry.StartAsync(cancellationToken: CancellationToken.None);
        ModuleEntry entry = registry.Find(moduleId: module.Manifest.Id)!;
        using ModuleOperationScope first = entry.TryBeginCall(
            cancellationToken: CancellationToken.None, state: out _)!;
        using ModuleOperationScope second = entry.TryBeginCall(
            cancellationToken: CancellationToken.None, state: out _)!;
        await Assert.That(value: first.Module).IsSameReferenceAs(expected: module);

        Task stopped = entry.StopAsync();
        await Assert.That(value: entry.StopAsync()).IsSameReferenceAs(expected: stopped);
        await Assert.That(value: entry.Info.State).IsEqualTo(expected: ModuleState.Stopping);
        await Assert.That(value: entry.TryBeginCall(cancellationToken: CancellationToken.None, state: out _)).IsNull();
        first.Dispose();
        first.Dispose();
        await Assert.That(value: second.Module).IsSameReferenceAs(expected: module);
        await Assert.That(value: stopped.IsCompleted).IsFalse();

        second.Dispose();
        await stopped.WaitAsync(timeout: Timeout);
        await Assert.That(value: entry.Info.State).IsEqualTo(expected: ModuleState.Stopped);
        await Assert.That(value: entry.TryBeginCall(cancellationToken: CancellationToken.None, state: out _)).IsNull();
    }

    /// <summary>Отменённый запрос не удерживает модуль и не мешает его остановке.</summary>
    [Test]
    public async Task CancelledRequest_ShouldNotBeginCall()
    {
        await using DispatchTestModule module = new DispatchTestModule(id: new ModuleId(Value: "first"));
        ModuleRegistry registry = CreateRegistry(modules: [module]);
        await registry.StartAsync(cancellationToken: CancellationToken.None);
        ModuleEntry entry = registry.Find(moduleId: module.Manifest.Id)!;
        CancellationToken cancelled = new CancellationToken(canceled: true);

        Assert.Throws<OperationCanceledException>(action: () => entry.TryBeginCall(
            cancellationToken: cancelled, state: out _));

        await entry.StopAsync().WaitAsync(timeout: Timeout);
    }

    /// <summary>Отмена ожидания не открывает реестр и не теряет вызовы разных модулей.</summary>
    [Test]
    public async Task StopTimeout_ShouldKeepRegistryClosedUntilAllModulesFinish()
    {
        await using DispatchTestModule first = new DispatchTestModule(id: new ModuleId(Value: "first"));
        await using DispatchTestModule second = new DispatchTestModule(id: new ModuleId(Value: "second"));
        ModuleRegistry registry = CreateRegistry(modules: [first, second]);
        await registry.StartAsync(cancellationToken: CancellationToken.None);
        ModuleEntry one = registry.Find(moduleId: first.Manifest.Id)!;
        ModuleEntry two = registry.Find(moduleId: second.Manifest.Id)!;
        using ModuleOperationScope firstCall = one.TryBeginCall(
            cancellationToken: CancellationToken.None, state: out _)!;
        using ModuleOperationScope secondCall = two.TryBeginCall(
            cancellationToken: CancellationToken.None, state: out _)!;

        using CancellationTokenSource deadline = new CancellationTokenSource();
        Task stopping = registry.StopAsync(cancellationToken: deadline.Token);
        await deadline.CancelAsync();
        await Assert.ThrowsAsync<OperationCanceledException>(action: async () => await stopping);
        await Assert.That(value: two.TryBeginCall(cancellationToken: CancellationToken.None, state: out _)).IsNull();

        Task retry = registry.StopAsync(cancellationToken: CancellationToken.None);
        firstCall.Dispose();
        await Assert.That(value: one.Info.State).IsEqualTo(expected: ModuleState.Stopped);
        await Assert.That(value: two.Info.State).IsEqualTo(expected: ModuleState.Stopping);
        await Assert.That(value: retry.IsCompleted).IsFalse();
        secondCall.Dispose();
        await retry.WaitAsync(timeout: Timeout);
    }

    /// <summary>Поздний результат инициализации не открывает доступ после начала остановки.</summary>
    [Test]
    [Arguments(values: true)]
    [Arguments(values: false)]
    public async Task StopDuringInitialization_ShouldWaitAndPreventRestart(bool fail)
    {
        TaskCompletionSource resume = new TaskCompletionSource(
            creationOptions: TaskCreationOptions.RunContinuationsAsynchronously);
        Exception? error = null;
        if (fail)
            error = new InvalidOperationException(message: "Late failure.");

        await using DispatchTestModule first = new DispatchTestModule(id: new ModuleId(Value: "first"))
        {
            ResumeInitialization = resume.Task,
            InitializationError = error,
        };
        await using DispatchTestModule second = new DispatchTestModule(id: new ModuleId(Value: "second"));
        ModuleRegistry registry = CreateRegistry(modules: [first, second]);
        Task startup = registry.StartAsync(cancellationToken: CancellationToken.None);
        ModuleEntry entry = registry.Find(moduleId: first.Manifest.Id)!;
        await Assert.That(value: entry.Info.State).IsEqualTo(expected: ModuleState.Initializing);
        await Assert.That(value: entry.TryBeginCall(cancellationToken: CancellationToken.None, state: out _)).IsNull();

        Task stopping = registry.StopAsync(cancellationToken: CancellationToken.None);
        await Assert.That(value: stopping.IsCompleted).IsFalse();
        await Assert.That(value: entry.Info.State).IsEqualTo(expected: ModuleState.Stopping);
        resume.SetResult();
        await Task.WhenAll(tasks: [startup, stopping]).WaitAsync(timeout: Timeout);

        await Assert.That(value: second.Host).IsNull();
        await Assert.That(value: registry.Modules.All(predicate: static info => info.State is ModuleState.Stopped))
            .IsTrue();
    }

    /// <summary>Отмена хостом прерывает запуск, включая доступ к уже запущенным модулям.</summary>
    [Test]
    [Arguments(values: true)]
    [Arguments(values: false)]
    public async Task CancelledStartup_ShouldCloseAllEntriesWithoutBlocking(bool activeCall)
    {
        using CancellationTokenSource cancellation = new CancellationTokenSource();
        TaskCompletionSource resume = new TaskCompletionSource(
            creationOptions: TaskCreationOptions.RunContinuationsAsynchronously);
        await using DispatchTestModule first = new DispatchTestModule(id: new ModuleId(Value: "first"));
        await using DispatchTestModule second = new DispatchTestModule(id: new ModuleId(Value: "second"))
        {
            ResumeInitialization = resume.Task,
        };
        ModuleRegistry registry = CreateRegistry(modules: [first, second]);
        Task startup = registry.StartAsync(cancellationToken: cancellation.Token);
        await Assert.That(value: first.Host).IsNotNull();
        ModuleEntry entry = registry.Find(moduleId: first.Manifest.Id)!;
        using ModuleOperationScope scope = entry.TryBeginCall(cancellationToken: CancellationToken.None, state: out _)!;
        if (!activeCall)
            scope.Dispose();

        await cancellation.CancelAsync();
        await Assert.ThrowsAsync<OperationCanceledException>(
            action: async () => await startup.WaitAsync(timeout: Timeout));
        if (activeCall)
            await Assert.That(value: entry.Info.State).IsEqualTo(expected: ModuleState.Stopping);

        scope.Dispose();
        await Assert.That(value: registry.Modules.All(predicate: static info => info.State is ModuleState.Stopped))
            .IsTrue();
    }

    private static ModuleRegistry CreateRegistry(IDockModule[] modules)
        => new ModuleRegistry(
            host: ModuleHostInfoFactory.Create(nodeId: TestNode.Home),
            modules: modules,
            logger: NullLogger<ModuleRegistry>.Instance
        );
}
