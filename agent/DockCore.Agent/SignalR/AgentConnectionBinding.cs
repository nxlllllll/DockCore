using DockCore.Sdk.Modules;
using DockCore.Shared.Transport;
using DockCore.Shared.Transport.Methods;

namespace DockCore.Agent.SignalR;

/// <summary>Типизированная привязка клиентского метода агента к его обработчику.</summary>
internal sealed class AgentConnectionBinding<TRequest>(
    ClientMethod<TRequest, AgentResponse> method,
    AgentRequestHandler<TRequest> handler
) : IAgentConnectionBinding
    where TRequest : IModuleRequest
{
    /// <inheritdoc />
    public void Bind(AgentHubConnection connection)
        => connection.On(method: method, handler: handler.HandleAsync);
}
