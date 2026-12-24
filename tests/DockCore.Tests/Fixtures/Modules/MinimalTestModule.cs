using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Modules;
using DockCore.Sdk.Modules.Models;
using DockCore.Sdk.Modules.Results;
using DockCore.Sdk.Sdui.Models;
using DockCore.Sdk.Sdui.Nodes;

namespace DockCore.Tests.Fixtures.Modules;

/// <summary>Минимальная тестовая реализация <see cref="IDockModule"/>.</summary>
internal sealed class MinimalTestModule : IDockModule
{
    public bool IsInitialized { get; private set; }

    public bool IsDisposed { get; private set; }

    ModuleManifest IDockModule.Manifest => Manifest;

    public ModuleManifest Manifest { get; } = new ModuleManifest
    {
        Id = new ModuleId(Value: "test.minimal"),
        DisplayName = "Minimal",
        Version = new Version(major: 1, minor: 0, build: 0, revision: 0),
    };

    ValueTask IDockModule.InitializeAsync(ModuleHostInfo host, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(argument: host);
        IsInitialized = true;
        return ValueTask.CompletedTask;
    }

    Task<SduiScreen> IDockModule.RenderAsync(
        ModuleRenderContext context,
        CancellationToken cancellationToken)
    {
        SduiScreen screen = new SduiScreen
        {
            ScreenId = $"node.{context.NodeId}.{Manifest.Id}",
            Title = Manifest.DisplayName,
            Root = new DividerNode(),
        };
        return Task.FromResult(result: screen);
    }

    Task<ModuleActionResult> IDockModule.ExecuteAsync(
        ModuleActionContext context,
        CancellationToken cancellationToken
    ) => Task.FromResult<ModuleActionResult>(
        result: ModuleActionResult.UnknownCommand(command: context.Command, moduleId: Manifest.Id)
    );

    ValueTask IAsyncDisposable.DisposeAsync()
    {
        IsDisposed = true;
        return ValueTask.CompletedTask;
    }
}
