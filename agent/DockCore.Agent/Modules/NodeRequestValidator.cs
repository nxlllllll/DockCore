using DockCore.Sdk.Modules;
using DockCore.Sdk.Modules.Models;
using DockCore.Shared.Pipelines;
using DockCore.Shared.Transport.Errors;

namespace DockCore.Agent.Modules;

/// <summary>Проверяет, что запрос адресован текущему узлу.</summary>
internal sealed class NodeRequestValidator(ModuleHostInfo host)
    : IValidator<IModuleRequest, NodeMismatchError>
{
    /// <inheritdoc />
    public ValueTask<NodeMismatchError?> ValidateAsync(
        IModuleRequest request,
        CancellationToken cancellationToken)
    {
        NodeMismatchError? error = null;
        if (host.NodeId != request.NodeId)
            error = new NodeMismatchError { NodeId = request.NodeId };

        return ValueTask.FromResult(result: error);
    }
}
