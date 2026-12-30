using DockCore.Sdk.Modules;
using DockCore.Sdk.Modules.Models;
using DockCore.Shared.Transport.Errors;
using DockCore.Shared.Validation;

namespace DockCore.Agent.Modules;

/// <summary>Проверяет, что запрос адресован текущему узлу.</summary>
internal sealed class NodeRequestValidator(ModuleHostInfo host) : Validator<IModuleRequest>
{
    private static readonly ValidationError NodeMismatch = new ValidationError(
        Code: TransportErrorCodes.NodeMismatch,
        Message: "Node ID must match the current agent.",
        PropertyName: "nodeId"
    );

    /// <inheritdoc />
    protected override void Validate(IModuleRequest request, ValidationContext context)
    {
        if (host.NodeId == request.NodeId)
            return;

        context.AddError(error: NodeMismatch);
    }
}
