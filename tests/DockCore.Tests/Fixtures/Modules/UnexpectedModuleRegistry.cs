using DockCore.Agent.Modules;
using DockCore.Sdk.Identifiers;
using DockCore.Shared.Transport;

namespace DockCore.Tests.Fixtures.Modules;

/// <summary>Прерывает тест, если отклонённый запрос дошёл до реестра модулей.</summary>
internal sealed class UnexpectedModuleRegistry : IModuleRegistry
{
    /// <inheritdoc />
    public IReadOnlyList<ModuleInfo> Modules
        => throw new InvalidOperationException(message: "Unexpected module enumeration.");

    /// <inheritdoc />
    public ModuleEntry? Find(ModuleId moduleId)
        => throw new InvalidOperationException(message: $"Unexpected lookup of module '{moduleId}'.");
}
