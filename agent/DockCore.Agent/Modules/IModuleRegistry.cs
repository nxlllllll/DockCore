using DockCore.Sdk.Identifiers;
using DockCore.Shared.Transport;

namespace DockCore.Agent.Modules;

/// <summary>Поиск модулей агента и получение их состояний.</summary>
internal interface IModuleRegistry
{
    /// <summary>Снимки состояний модулей в порядке регистрации.</summary>
    IReadOnlyList<ModuleInfo> Modules { get; }

    /// <summary>Находит запись модуля независимо от состояния или возвращает null.</summary>
    ModuleEntry? Find(ModuleId moduleId);
}
