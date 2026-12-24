using DockCore.Sdk.Modules;

namespace DockCore.Agent.Modules;

/// <summary>Удерживает модуль на время инициализации или обработки одного запроса.</summary>
internal sealed class ModuleOperationScope(ModuleEntry entry, IDockModule module) : IDisposable
{
    private ModuleEntry? _entry = entry;

    /// <summary>Экземпляр модуля для использования в пределах текущей операции.</summary>
    public IDockModule Module { get; } = module;

    /// <inheritdoc />
    public void Dispose()
        => Interlocked.Exchange(location1: ref _entry, value: null)?.Release();
}
