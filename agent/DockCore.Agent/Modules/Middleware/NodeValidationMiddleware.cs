using DockCore.Sdk.Modules;
using DockCore.Sdk.Modules.Results;
using DockCore.Shared.Pipelines;
using DockCore.Shared.Transport.Errors;
using DockCore.Shared.Validation;

namespace DockCore.Agent.Modules.Middleware;

internal sealed class NodeValidationMiddleware<TRequest>(
    IValidator<IModuleRequest> validator
) : IPipelineMiddleware<TRequest, ModuleActionResult>
    where TRequest : IModuleRequest
{
    /// <inheritdoc />
    public async Task<ModuleActionResult> InvokeAsync(
        TRequest input,
        IRequestHandler<TRequest, ModuleActionResult> next,
        CancellationToken cancellationToken)
    {
        ValidationResult result = await validator.ValidateAsync(
            request: input,
            cancellationToken: cancellationToken
        );
        if (!result.IsValid)
            return ModuleActionResult.Failure(error: new NodeMismatchError { NodeId = input.NodeId });

        return await next.HandleAsync(input: input, cancellationToken: cancellationToken);
    }
}
