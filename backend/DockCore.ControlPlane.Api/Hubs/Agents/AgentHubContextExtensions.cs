using DockCore.ControlPlane.Api.Nodes.Models;
using DockCore.Sdk.Identifiers;
using Microsoft.AspNetCore.SignalR;

namespace DockCore.ControlPlane.Api.Hubs.Agents;

/// <summary>Связывает аутентифицированного агента с подключением SignalR.</summary>
internal static class AgentHubContextExtensions
{
    extension(HubCallerContext context)
    {
        /// <summary>Сведения об агенте на весь срок подключения.</summary>
        public AgentConnectionFeature Agent => context.Features.Get<AgentConnectionFeature>()
            ?? throw new InvalidOperationException(message: "Agent connection is not initialized.");

        /// <summary>Получает идентификатор узла из подтверждённой сервером личности.</summary>
        public void InitializeAgent()
        {
            if (!NodeId.TryParse(value: context.UserIdentifier, result: out NodeId? nodeId))
                throw new HubException(message: "Invalid node identity.");

            context.Features.Set(instance: new AgentConnectionFeature(
                nodeId: nodeId,
                connectionId: new ConnectionId(Value: context.ConnectionId)
            ));
        }
    }
}
