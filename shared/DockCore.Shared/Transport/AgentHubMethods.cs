namespace DockCore.Shared.Transport;

/// <summary>Имена методов хаба Control Plane, доступных агенту.</summary>
public static class AgentHubMethods
{
    /// <summary>Регистрация узла и его модулей на текущем соединении.</summary>
    public const string RegisterNode = nameof(RegisterNode);
}
