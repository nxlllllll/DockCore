namespace DockCore.Shared.Errors;

/// <summary>Стабильные коды ошибок выполнения операций.</summary>
public static class OperationErrorCodes
{
    /// <summary>Узел уже зарегистрирован на этом подключении.</summary>
    public const string AlreadyRegistered = "already_registered";

    /// <summary>Запрос не прошёл валидацию.</summary>
    public const string ValidationFailed = "validation_failed";

    /// <summary>Узел не зарегистрирован в Control Plane.</summary>
    public const string NodeNotFound = "node_not_found";

    /// <summary>Узел зарегистрирован, но агент отключён.</summary>
    public const string NodeOffline = "node_offline";

    /// <summary>Агент не ответил за отведённое время.</summary>
    public const string AgentTimeout = "agent_timeout";

    /// <summary>Во время вызова агент отключился или сменил подключение.</summary>
    public const string AgentConnectionLost = "agent_connection_lost";

    /// <summary>Не удалось получить корректный ответ агента.</summary>
    public const string AgentInvocationFailed = "agent_invocation_failed";
}
