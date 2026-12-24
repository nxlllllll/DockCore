using DockCore.Shared.Transport;

namespace DockCore.Agent.Modules;

internal static class ModuleStateExtensions
{
    /// <summary>Проверяет допустимость перехода между состояниями модуля.</summary>
    public static bool CanTransitionTo(
        this ModuleState current,
        ModuleState next
    ) => current switch
    {
        ModuleState.Created => next is ModuleState.Initializing or ModuleState.Stopping,
        ModuleState.Initializing => next is ModuleState.Running or ModuleState.Faulted or ModuleState.Stopping,
        ModuleState.Running or ModuleState.Faulted => next is ModuleState.Stopping,
        ModuleState.Stopping => next is ModuleState.Stopped,
        _ => false,
    };
}
