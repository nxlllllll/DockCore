using DockCore.Sdk.Modules;
using DockCore.Sdk.Modules.Results;
using DockCore.Shared.Pipelines;
using DockCore.Shared.Transport;
using DockCore.Shared.Transport.Methods;

namespace DockCore.Agent.Modules.Middleware;

internal sealed class ModuleExceptionMiddleware<TRequest>(
    ClientMethod<TRequest, AgentResponse> method
) : IPipelineMiddleware<ModuleCall<TRequest>, ModuleActionResult>
    where TRequest : IModuleRequest
{
    /// <inheritdoc />
    public async Task<ModuleActionResult> InvokeAsync(
        ModuleCall<TRequest> input,
        IRequestHandler<ModuleCall<TRequest>, ModuleActionResult> next,
        CancellationToken cancellationToken)
    {
        try
        {
            return await next.HandleAsync(input: input, cancellationToken: cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            return ModuleActionResult.ExecutionFailed(
                operation: method.Name,
                reason: "The module could not complete the operation.",
                exception: exception
            );
        }
    }
}
