using DockCore.Sdk.Identifiers;

namespace DockCore.Sdk.Modules;

/// <summary>Запрос, адресованный модулю на конкретном узле.</summary>
public interface IModuleRequest
{
    /// <summary>Идентификатор целевого узла.</summary>
    NodeId NodeId { get; }

    /// <summary>Идентификатор модуля на узле.</summary>
    ModuleId ModuleId { get; }
}
