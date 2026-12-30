using System.Collections.Immutable;
using DockCore.ControlPlane.Api.Nodes.Models;
using DockCore.Sdk.Identifiers;
using DockCore.Shared.Transport;

namespace DockCore.ControlPlane.Api.Nodes;

/// <summary>Создаёт снимок узла для нового подключения агента.</summary>
internal sealed class RegisteredNodeFactory(TimeProvider timeProvider)
{
    /// <summary>Фиксирует время регистрации и список модулей узла.</summary>
    public RegisteredNode Create(
        NodeId nodeId,
        RegisterNodeRequest request,
        ConnectionId connectionId,
        CancellationToken connectionAborted = default
    ) => new RegisteredNode
    {
        Id = nodeId,
        Info = request.Node,
        Modules = [.. request.Modules],
        Connection = new NodeConnection
        {
            Id = connectionId,
            RegisteredAt = timeProvider.GetUtcNow(),
            Aborted = connectionAborted,
        },
    };
}
