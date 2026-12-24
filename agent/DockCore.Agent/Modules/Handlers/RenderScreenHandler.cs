using DockCore.Sdk.Modules.Models;
using DockCore.Sdk.Modules.Results;
using DockCore.Sdk.Sdui.Models;
using DockCore.Shared.Pipelines;
using DockCore.Shared.Transport;

namespace DockCore.Agent.Modules.Handlers;

internal sealed class RenderScreenHandler
    : IRequestHandler<ModuleCall<SduiScreenRequest>, ModuleActionResult>
{
    /// <inheritdoc />
    public async Task<ModuleActionResult> HandleAsync(
        ModuleCall<SduiScreenRequest> input,
        CancellationToken cancellationToken)
    {
        ModuleRenderContext context = new ModuleRenderContext
        {
            NodeId = input.Request.NodeId,
            Route = input.Request.Route,
        };

        SduiScreen screen = await input.Module.RenderAsync(
            context: context,
            cancellationToken: cancellationToken
        );
        return ModuleActionResult.Success(screen: screen);
    }
}
