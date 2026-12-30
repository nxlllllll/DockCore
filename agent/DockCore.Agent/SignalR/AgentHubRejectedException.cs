using System.Net;

namespace DockCore.Agent.SignalR;

/// <summary>Сигнализирует о систематическом отказе хаба в доступе или регистрации узла.</summary>
internal sealed class AgentHubRejectedException : Exception
{
    /// <summary>Создаёт исключение после исчерпания попыток при отказе хаба.</summary>
    public AgentHubRejectedException(
        string message,
        HttpStatusCode? statusCode = null,
        Exception? innerException = null
    ) : base(
        message: message,
        innerException: innerException
    ) => StatusCode = statusCode;

    /// <summary>HTTP-код отказа, если отклонение произошло на этапе аутентификации.</summary>
    public HttpStatusCode? StatusCode { get; }
}
