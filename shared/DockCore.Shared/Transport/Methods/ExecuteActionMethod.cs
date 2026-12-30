using DockCore.Sdk.Sdui.Models;

namespace DockCore.Shared.Transport.Methods;

/// <summary>Метод выполнения команды модуля на агенте.</summary>
public sealed class ExecuteActionMethod : ClientMethod<SduiActionRequest, AgentResponse>
{
    private ExecuteActionMethod()
    { }

    /// <summary>Единственный экземпляр описания метода выполнения команды модуля.</summary>
    public static ExecuteActionMethod Instance { get; } = new ExecuteActionMethod();

    /// <inheritdoc />
    public override string Name => "ExecuteAction";
}
