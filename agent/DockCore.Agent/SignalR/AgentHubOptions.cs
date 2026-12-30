namespace DockCore.Agent.SignalR;

/// <summary>Параметры подключения агента к хабу Control Plane.</summary>
internal sealed class AgentHubOptions
{
    /// <summary>Раздел конфигурации клиента.</summary>
    public const string SectionName = "AgentHub";

    /// <summary>Абсолютный адрес хаба.</summary>
    public required Uri Url { get; init; }

    /// <summary>Сколько ждать подтверждения одной регистрации узла.</summary>
    public TimeSpan RegistrationTimeout { get; init; } = TimeSpan.FromSeconds(seconds: 15);

    /// <summary>Начальная задержка перед повторной попыткой регистрации.</summary>
    public TimeSpan RetryDelay { get; init; } = TimeSpan.FromSeconds(seconds: 2);

    /// <summary>Максимальная задержка между попытками.</summary>
    public TimeSpan MaxRetryDelay { get; init; } = TimeSpan.FromSeconds(seconds: 30);

    /// <summary>Разносит во времени повторные подключения разных агентов.</summary>
    public bool UseJitter { get; init; } = true;

    /// <summary>Сколько подряд идущих отказов в доступе или регистрации допускается до остановки агента.</summary>
    public int MaxRejectionAttempts { get; init; } = 3;
}
