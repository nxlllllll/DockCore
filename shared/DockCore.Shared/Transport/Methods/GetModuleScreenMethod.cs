namespace DockCore.Shared.Transport.Methods;

/// <summary>Метод запроса экрана модуля на агенте.</summary>
public sealed class GetModuleScreenMethod : ClientMethod<SduiScreenRequest, AgentResponse>
{
    private GetModuleScreenMethod()
    { }

    /// <summary>Единственный экземпляр описания метода получения экрана модуля.</summary>
    public static GetModuleScreenMethod Instance { get; } = new GetModuleScreenMethod();

    /// <inheritdoc />
    public override string Name => "GetModuleScreen";
}
