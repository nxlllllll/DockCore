using DockCore.Sdk.Sdui.Models;
using DockCore.Shared.Results;
using DockCore.Shared.Transport;

namespace DockCore.ControlPlane.Api.Hubs.Agents;

/// <summary>Отправляет запрос на текущее подключение узла и ожидает ответ агента.</summary>
internal interface IAgentClient
{
    /// <summary>Запрашивает экран модуля по указанному маршруту.</summary>
    Task<AgentCallResult> GetModuleScreenAsync(
        SduiScreenRequest request,
        CancellationToken cancellationToken
    );

    /// <summary>Передаёт команду модулю без автоматического повтора.</summary>
    Task<AgentCallResult> ExecuteActionAsync(
        SduiActionRequest request,
        CancellationToken cancellationToken
    );
}
