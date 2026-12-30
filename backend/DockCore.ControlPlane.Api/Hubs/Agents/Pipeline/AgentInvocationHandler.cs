using DockCore.Sdk.Modules.Results;
using DockCore.Shared.Pipelines;
using DockCore.Shared.Results;
using DockCore.Shared.Transport;
using Microsoft.AspNetCore.SignalR;

namespace DockCore.ControlPlane.Api.Hubs.Agents.Pipeline;

/// <summary>
/// Выполняет вызов SignalR Client Results на подключении агента и разбирает ответ модуля.
/// </summary>
internal sealed class AgentInvocationHandler : IRequestHandler<ResolvedAgentCall, AgentCallResult>
{
    /// <inheritdoc />
    public async Task<AgentCallResult> HandleAsync(
        ResolvedAgentCall input,
        CancellationToken cancellationToken)
    {
        AgentResponse response = await input.Client.InvokeAsync<AgentResponse>(
            method: input.Request.Method.Name,
            arg1: input.Request.Payload,
            cancellationToken: cancellationToken
        ) ?? throw new InvalidDataException(message: "Missing agent response.");

        return response.Result switch
        {
            ModuleActionSuccessResult success => success,
            ModuleActionFailedResult failure => failure.Error,
            _ => throw new InvalidDataException(message: "Unknown module response."),
        };
    }
}
