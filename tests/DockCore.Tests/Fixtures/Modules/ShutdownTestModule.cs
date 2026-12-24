using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Modules;
using DockCore.Sdk.Modules.Models;
using DockCore.Sdk.Modules.Results;
using DockCore.Sdk.Sdui.Models;

namespace DockCore.Tests.Fixtures.Modules;

/// <summary>Удерживает команду в finally после отмены и фиксирует момент освобождения модуля.</summary>
internal sealed class ShutdownTestModule : IDockModule
{
    private readonly TaskCompletionSource _started = CreateSignal();
    private readonly TaskCompletionSource _cleaning = CreateSignal();
    private readonly TaskCompletionSource _resume = CreateSignal();
    private bool _finished;

    /// <inheritdoc />
    public ModuleManifest Manifest { get; } = new ModuleManifest
    {
        Id = new ModuleId(Value: "test.shutdown"),
        DisplayName = "Shutdown",
        Version = new Version(major: 1, minor: 0, build: 0, revision: 0),
    };

    /// <summary>Команда начала выполнение.</summary>
    public Task Started => _started.Task;

    /// <summary>Модуль начал очистку после отмены.</summary>
    public Task Cleaning => _cleaning.Task;

    /// <summary>Контейнер освободил модуль после выхода из finally.</summary>
    public bool DisposedAfterCleanup { get; private set; }

    /// <summary>Разрешает команде завершить очистку.</summary>
    public void FinishCleanup()
        => _resume.TrySetResult();

    /// <inheritdoc />
    public ValueTask InitializeAsync(ModuleHostInfo host, CancellationToken cancellationToken)
        => ValueTask.CompletedTask;

    /// <inheritdoc />
    public Task<SduiScreen> RenderAsync(ModuleRenderContext context, CancellationToken cancellationToken)
        => Task.FromResult(result: DispatchTestModule.Screen);

    /// <inheritdoc />
    public async Task<ModuleActionResult> ExecuteAsync(ModuleActionContext context, CancellationToken cancellationToken)
    {
        _started.SetResult();
        try
        {
            await Task.Delay(delay: Timeout.InfiniteTimeSpan, cancellationToken: cancellationToken);
            return ModuleActionResult.Success(screen: DispatchTestModule.Screen);
        }
        finally
        {
            _cleaning.SetResult();
            await _resume.Task;
            _finished = true;
        }
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        DisposedAfterCleanup = _finished;
        return ValueTask.CompletedTask;
    }

    private static TaskCompletionSource CreateSignal()
        => new TaskCompletionSource(creationOptions: TaskCreationOptions.RunContinuationsAsynchronously);
}
