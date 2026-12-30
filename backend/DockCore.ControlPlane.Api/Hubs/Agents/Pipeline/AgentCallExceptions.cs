using System.Text.Json;
using Microsoft.AspNetCore.SignalR;

namespace DockCore.ControlPlane.Api.Hubs.Agents.Pipeline;

/// <summary>Классифицирует транспортные и сериализационные исключения исходящих вызовов к агенту.</summary>
internal static class AgentCallExceptions
{
    /// <summary>Определяет, относится ли исключение к сбою доставки или разбора ответа агента.</summary>
    public static bool IsDeliveryFailure(Exception error)
        => error is OperationCanceledException or HubException or IOException or InvalidDataException or JsonException;
}
