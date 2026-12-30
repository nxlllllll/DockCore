using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Modules;
using DockCore.Shared.Transport;
using DockCore.Shared.Transport.Methods;

namespace DockCore.ControlPlane.Api.Hubs.Agents.Pipeline;

/// <summary>Исходящий запрос к модулю агента для прохождения через конвейер вызовов.</summary>
internal sealed record AgentCallRequest
{
    private AgentCallRequest(SignalRMethod method, IModuleRequest payload)
    {
        Method = method;
        Payload = payload;
    }

    /// <summary>Типизированное описание вызываемого клиентского метода.</summary>
    public SignalRMethod Method { get; }

    /// <summary>Тело запроса, отправляемое агенту.</summary>
    public IModuleRequest Payload { get; }

    /// <summary>Идентификатор целевого узла.</summary>
    public NodeId NodeId => Payload.NodeId;

    /// <summary>Создаёт типизированный запрос конвейера для клиентского метода.</summary>
    public static AgentCallRequest Create<TRequest>(
        ClientMethod<TRequest, AgentResponse> method,
        TRequest request
    ) where TRequest : IModuleRequest
        => new AgentCallRequest(method: method, payload: request);
}
