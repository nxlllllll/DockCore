using DockCore.ControlPlane.Api.Hubs.Agents.Pipeline;
using DockCore.Sdk.Sdui.Models;
using DockCore.Shared.Pipelines;
using DockCore.Shared.Results;
using DockCore.Shared.Transport;
using DockCore.Shared.Transport.Methods;

namespace DockCore.ControlPlane.Api.Hubs.Agents;

/// <summary>Вызывает агента через единый исходящий конвейер SignalR.</summary>
internal sealed class AgentClient(
    IRequestHandler<AgentCallRequest, AgentCallResult> pipeline
) : IAgentClient
{
    /// <inheritdoc />
    public async Task<AgentCallResult> GetModuleScreenAsync(
        SduiScreenRequest request,
        CancellationToken cancellationToken
    ) => await pipeline.HandleAsync(
        input: AgentCallRequest.Create(method: GetModuleScreenMethod.Instance, request: request),
        cancellationToken: cancellationToken
    );

    /// <inheritdoc />
    public async Task<AgentCallResult> ExecuteActionAsync(
        SduiActionRequest request,
        CancellationToken cancellationToken
    ) => await pipeline.HandleAsync(
        input: AgentCallRequest.Create(method: ExecuteActionMethod.Instance, request: request),
        cancellationToken: cancellationToken
    );
}
