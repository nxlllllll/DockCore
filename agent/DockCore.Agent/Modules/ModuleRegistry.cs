using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Modules;
using DockCore.Sdk.Modules.Models;
using DockCore.Shared.Transport;

namespace DockCore.Agent.Modules;

/// <summary>Индексирует модули в порядке регистрации и управляет их запуском и остановкой.</summary>
internal sealed class ModuleRegistry : IModuleRegistry, IHostedService
{
    private readonly ModuleHostInfo _host;
    private readonly OrderedDictionary<ModuleId, ModuleEntry> _entries = new OrderedDictionary<ModuleId, ModuleEntry>();

    /// <summary>Проверяет уникальность идентификаторов до инициализации первого модуля.</summary>
    public ModuleRegistry(
        ModuleHostInfo host,
        IEnumerable<IDockModule> modules,
        ILogger<ModuleRegistry> logger)
    {
        _host = host;
        foreach (IDockModule module in modules)
        {
            ModuleEntry entry = new ModuleEntry(module: module, logger: logger);
            ModuleId id = entry.Info.Manifest.Id;
            if (!_entries.TryAdd(key: id, value: entry))
                throw new InvalidOperationException(message: $"Duplicate module ID '{id}'.");
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<ModuleInfo> Modules
        => _entries.Values.Select(selector: static entry => entry.Info).ToArray();

    /// <inheritdoc />
    public ModuleEntry? Find(ModuleId moduleId)
        => _entries.GetValueOrDefault(key: moduleId);

    /// <inheritdoc />
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            foreach (ModuleEntry entry in _entries.Values)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await entry.InitializeAsync(host: _host, cancellationToken: cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await StopAsync(cancellationToken: cancellationToken);
            throw;
        }
    }

    /// <inheritdoc />
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        Task stopped = Task.WhenAll(tasks: _entries.Values.Select(selector: static entry => entry.StopAsync()));
        await stopped.WaitAsync(cancellationToken: cancellationToken);
    }
}
