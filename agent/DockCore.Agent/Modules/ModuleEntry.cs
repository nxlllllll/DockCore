using System.Collections.Immutable;
using DockCore.Sdk.Modules;
using DockCore.Sdk.Modules.Models;
using DockCore.Shared.Transport;
using ZLogger;

namespace DockCore.Agent.Modules;

/// <summary>Управляет жизненным циклом и доступом к одному модулю.</summary>
internal sealed class ModuleEntry(IDockModule module, ILogger logger)
{
    private readonly TaskCompletionSource _stopped = new TaskCompletionSource(
        creationOptions: TaskCreationOptions.RunContinuationsAsynchronously
    );
    private ModuleInfo _info = new ModuleInfo
    {
        Manifest = module.Manifest,
        State = ModuleState.Created,
    };

    // Реестр удерживает одну ссылку до первого перехода в Stopping.
    private int _references = 1;

    /// <summary>Текущий снимок состояния модуля.</summary>
    public ModuleInfo Info => Volatile.Read(location: ref _info);

    /// <summary>Инициализирует модуль и сохраняет локальный сбой в журнале агента.</summary>
    public async ValueTask InitializeAsync(
        ModuleHostInfo host,
        CancellationToken cancellationToken)
    {
        using ModuleOperationScope scope = BeginOperation();
        if (!TryTransition(next: ModuleState.Initializing))
            return;

        try
        {
            await scope.Module.InitializeAsync(host: host, cancellationToken: cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            TryTransition(next: ModuleState.Running);
        }
        catch (Exception exception)
        {
            cancellationToken.ThrowIfCancellationRequested();
            TryTransition(next: ModuleState.Faulted);
            logger.ZLogError(
                exception: exception,
                message: $"Failed to initialize module {Info.Manifest.Id}."
            );
        }
    }

    /// <summary>Разрешает вызов работающего модуля и возвращает состояние на момент проверки.</summary>
    public ModuleOperationScope? TryBeginCall(
        CancellationToken cancellationToken,
        out ModuleState state)
    {
        cancellationToken.ThrowIfCancellationRequested();

        ModuleOperationScope scope = BeginOperation();
        state = Info.State;
        if (state is ModuleState.Running)
            return scope;

        scope.Dispose();
        return null;
    }

    /// <summary>Закрывает доступ и ждёт завершения инициализации и всех вызовов.</summary>
    public Task StopAsync()
    {
        if (TryTransition(next: ModuleState.Stopping))
            Release();

        return _stopped.Task;
    }

    // Учитываем операцию до проверки состояния, чтобы остановка дождалась и инициализации, и вызовов.
    private ModuleOperationScope BeginOperation()
    {
        Interlocked.Increment(location: ref _references);
        return new ModuleOperationScope(entry: this, module: module);
    }

    internal void Release()
    {
        if (Interlocked.Decrement(location: ref _references) is not 0)
            return;

        if (TryTransition(next: ModuleState.Stopped))
            _stopped.SetResult();
    }

    private bool TryTransition(ModuleState next) => ImmutableInterlocked.Update(
        location: ref _info,
        transformer: Transition,
        transformerArgument: next
    );

    private static ModuleInfo Transition(ModuleInfo current, ModuleState next)
    {
        if (!current.State.CanTransitionTo(next: next))
            return current;

        return current with { State = next };
    }
}
