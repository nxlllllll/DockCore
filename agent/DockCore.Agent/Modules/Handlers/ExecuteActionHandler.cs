using DockCore.Sdk.Modules.Models;
using DockCore.Sdk.Modules.Results;
using DockCore.Sdk.Sdui.Models;
using DockCore.Shared.Pipelines;

namespace DockCore.Agent.Modules.Handlers;

internal sealed class ExecuteActionHandler
    : IRequestHandler<ModuleCall<SduiActionRequest>, ModuleActionResult>
{
    /// <inheritdoc />
    public async Task<ModuleActionResult> HandleAsync(
        ModuleCall<SduiActionRequest> input,
        CancellationToken cancellationToken)
    {
        ModuleActionContext context = new ModuleActionContext
        {
            NodeId = input.Request.NodeId,
            Command = input.Request.Command,
            Payload = input.Request.Payload,
            ConfirmedInput = input.Request.ConfirmedInput,
        };

        return await input.Module.ExecuteAsync(
            context: context,
            cancellationToken: cancellationToken
        );
    }
}
