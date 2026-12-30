using DockCore.ControlPlane.Api.Authentication;
using DockCore.ControlPlane.Api.Nodes;
using DockCore.ControlPlane.Api.Nodes.Models;
using DockCore.Shared.Errors;
using DockCore.Shared.Results;
using DockCore.Shared.Transport;
using DockCore.Shared.Transport.Methods;
using DockCore.Shared.Validation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using ZLogger;

namespace DockCore.ControlPlane.Api.Hubs.Agents;

/// <summary>Регистрирует агентов и отслеживает отключение узлов.</summary>
[Authorize(Policy = NodeAuthenticationDefaults.Policy)]
internal sealed class AgentHub(
    INodeRegistry registry,
    RegisteredNodeFactory factory,
    ILogger<AgentHub> logger
) : Hub
{
    /// <inheritdoc />
    public override async Task OnConnectedAsync()
    {
        Context.InitializeAgent();
        await base.OnConnectedAsync();
    }

    /// <summary>Регистрирует узел и его модули один раз на подключение.</summary>
    [HubMethodName(name: RegisterNodeMethod.MethodName)]
    [Validate<RegisterNodeRequestValidator>]
    public RegisterNodeResult RegisterNode(RegisterNodeRequest request)
    {
        AgentConnectionFeature agent = Context.Agent;
        if (agent.IsRegistered)
            return new AlreadyRegisteredError();

        RegisteredNode node = factory.Create(
            nodeId: agent.NodeId,
            request: request,
            connectionId: agent.ConnectionId,
            connectionAborted: Context.ConnectionAborted
        );
        registry.Register(node: node);
        agent.MarkRegistered();

        string modules = String.Join(separator: ", ", values: node.Modules.Select(
            selector: static module => $"{module.Manifest.Id} ({module.State})"
        )).ReplaceLineEndings(replacementText: " ");
        logger.ZLogInformation(message:
            $"Registered node {agent.NodeId} on connection {agent.ConnectionId} " +
            $"with {node.Modules.Length} modules: {modules}"
        );
        return new NodeRegistered();
    }

    /// <inheritdoc />
    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        AgentConnectionFeature agent = Context.Agent;
        if (agent.IsRegistered)
        {
            if (registry.Disconnect(nodeId: agent.NodeId, connectionId: agent.ConnectionId))
                logger.ZLogInformation(message: $"Node {agent.NodeId} is offline.");
            else
                logger.ZLogDebug(message: $"Ignored disconnect of replaced connection {agent.ConnectionId}.");
        }

        await base.OnDisconnectedAsync(exception: exception);
    }
}
