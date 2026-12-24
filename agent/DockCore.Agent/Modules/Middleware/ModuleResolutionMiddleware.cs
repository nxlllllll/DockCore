using DockCore.Sdk.Modules;
using DockCore.Sdk.Modules.Results;
using DockCore.Shared.Pipelines;
using DockCore.Shared.Transport;
using DockCore.Shared.Transport.Errors;

namespace DockCore.Agent.Modules.Middleware;

internal sealed class ModuleResolutionMiddleware<TRequest>(
    IModuleRegistry registry
) : IPipelineMiddleware<TRequest, ModuleCall<TRequest>, ModuleActionResult>
    where TRequest : IModuleRequest
{
    /// <inheritdoc />
    public async Task<ModuleActionResult> InvokeAsync(
        TRequest input,
        IRequestHandler<ModuleCall<TRequest>, ModuleActionResult> next,
        CancellationToken cancellationToken)
    {
        ModuleEntry? entry = registry.Find(moduleId: input.ModuleId);
        if (entry is null)
            return ModuleActionResult.Failure(error: new ModuleNotFoundError { ModuleId = input.ModuleId });

        using ModuleOperationScope? scope = entry.TryBeginCall(
            cancellationToken: cancellationToken,
            state: out ModuleState state
        );
        if (scope is null)
        {
            return ModuleActionResult.Failure(error: new ModuleUnavailableError
            {
                ModuleId = input.ModuleId,
                State = state,
            });
        }

        ModuleCall<TRequest> call = new ModuleCall<TRequest>(
            Request: input,
            Module: scope.Module
        );
        return await next.HandleAsync(input: call, cancellationToken: cancellationToken);
    }
}
