using DockCore.Sdk.Results;
using DockCore.Shared.Pipelines;
using DockCore.Shared.Results;
using DockCore.Shared.Transport;
using DockCore.Shared.Transport.Methods;
using ZLogger;

namespace DockCore.Agent.SignalR.Pipeline;

/// <summary>Отправляет запрос регистрации узла и его модулей по активному подключению.</summary>
internal sealed class RegisterNodeHandler(
    NodeRegistrationFactory registrations,
    ILogger<RegisterNodeHandler> logger
) : IRequestHandler<AgentHubConnection, RegisterNodeResult>
{
    /// <inheritdoc />
    public async Task<RegisterNodeResult> HandleAsync(
        AgentHubConnection input,
        CancellationToken cancellationToken)
    {
        RegisterNodeRequest request = registrations.Create();
        RegisterNodeResult result = await input.InvokeAsync(
            method: RegisterNodeMethod.Instance,
            request: request,
            cancellationToken: cancellationToken
        );
        if (result.IsSuccess)
            logger.ZLogInformation(message: $"Registered node with {request.Modules.Count} modules.");

        return result;
    }
}
