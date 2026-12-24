using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Modules;
using DockCore.Sdk.Modules.Models;
using DockCore.Sdk.Modules.Results;
using DockCore.Sdk.Sdui.Models;
using DockCore.Sdk.Sdui.Nodes;

namespace DockCore.Tests.Fixtures.Modules;

/// <summary>Запоминает обращения конвейера и позволяет прервать вызов модуля.</summary>
internal sealed class DispatchTestModule(ModuleId id) : IDockModule
{
    /// <summary>Экран для успешного ответа.</summary>
    public static SduiScreen Screen { get; } = new SduiScreen
    {
        ScreenId = "test.screen",
        Title = "Test",
        Root = new DividerNode(),
    };

    /// <inheritdoc />
    public ModuleManifest Manifest { get; } = new ModuleManifest
    {
        Id = id,
        DisplayName = id.Value,
        Version = new Version(major: 1, minor: 0, build: 0, revision: 0),
    };

    /// <summary>Сведения об узле, полученные при инициализации.</summary>
    public ModuleHostInfo? Host { get; private set; }

    /// <summary>Ошибка инициализации для проверки публикации реестра.</summary>
    public Exception? InitializationError { get; init; }

    /// <summary>Позволяет удержать инициализацию во время остановки или отмены запуска.</summary>
    public Task? ResumeInitialization { get; init; }

    /// <summary>Контекст последнего запроса экрана.</summary>
    public ModuleRenderContext? RenderContext { get; private set; }

    /// <summary>Контекст последней команды.</summary>
    public ModuleActionContext? ActionContext { get; private set; }

    /// <summary>Токен, переданный конвейером.</summary>
    public CancellationToken Token { get; private set; }

    /// <summary>Число вызовов отрисовки или команды.</summary>
    public int Calls { get; private set; }

    /// <summary>Действие внутри вызова модуля до проверки отмены.</summary>
    public Action? OnInvoke { get; init; }

    /// <summary>Позволяет удержать команду до завершения параллельного запроса.</summary>
    public Task? ResumeExecution { get; init; }

    /// <summary>Результат выполнения команды.</summary>
    public ModuleActionResult Result { get; init; } = ModuleActionResult.Success(screen: Screen, message: "Done");

    /// <inheritdoc />
    public async ValueTask InitializeAsync(ModuleHostInfo host, CancellationToken cancellationToken)
    {
        if (ResumeInitialization is { } resume)
            await resume.WaitAsync(cancellationToken: cancellationToken);

        if (InitializationError is { } error)
            throw error;

        Host = host;
    }

    /// <inheritdoc />
    public Task<SduiScreen> RenderAsync(ModuleRenderContext context, CancellationToken cancellationToken)
    {
        RenderContext = context;
        RecordCall(cancellationToken: cancellationToken);
        return Task.FromResult(result: Screen);
    }

    /// <inheritdoc />
    public async Task<ModuleActionResult> ExecuteAsync(ModuleActionContext context, CancellationToken cancellationToken)
    {
        ActionContext = context;
        RecordCall(cancellationToken: cancellationToken);
        if (ResumeExecution is { } resume)
            await resume.WaitAsync(cancellationToken: cancellationToken);

        return Result;
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
        => ValueTask.CompletedTask;

    private void RecordCall(CancellationToken cancellationToken)
    {
        Calls++;
        Token = cancellationToken;
        OnInvoke?.Invoke();
        cancellationToken.ThrowIfCancellationRequested();
    }
}
