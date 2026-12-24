namespace DockCore.Shared.Transport;

/// <summary>Имена методов агента, доступных для вызова из Control Plane.</summary>
public static class AgentMethods
{
    /// <summary>Получить экран модуля.</summary>
    public const string GetModuleScreen = "GetModuleScreen";

    /// <summary>Выполнить команду модуля.</summary>
    public const string ExecuteAction = "ExecuteAction";
}
