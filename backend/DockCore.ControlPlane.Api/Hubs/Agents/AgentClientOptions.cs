namespace DockCore.ControlPlane.Api.Hubs.Agents;

/// <summary>Настройки вызовов агента из Control Plane.</summary>
internal sealed class AgentClientOptions
{
    /// <summary>Раздел конфигурации клиента.</summary>
    public const string SectionName = "AgentClient";

    /// <summary>Сколько ждать ответ на запрос экрана или выполнение команды.</summary>
    public TimeSpan RequestTimeout { get; init; } = TimeSpan.FromSeconds(seconds: 15);
}
