using DockCore.Sdk.Modules;
using DockCore.Sdk.Modules.Results;
using DockCore.Shared.Pipelines;
using DockCore.Shared.Transport.Errors;

namespace DockCore.Agent.Modules.Middleware;

internal sealed class NodeValidationMiddleware<TRequest>(
    IValidator<IModuleRequest, NodeMismatchError> validator
) : IPipelineMiddleware<TRequest, ModuleActionResult>
    where TRequest : IModuleRequest
{
    /// <inheritdoc />
    public async Task<ModuleActionResult> InvokeAsync(
        TRequest input,
        IRequestHandler<TRequest, ModuleActionResult> next,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(argument: input);
        cancellationToken.ThrowIfCancellationRequested();

        NodeMismatchError? error = await validator.ValidateAsync(
            request: input,
            cancellationToken: cancellationToken
        );
        if (error is not null)
            return ModuleActionResult.Failure(error: error);

        return await next.HandleAsync(input: input, cancellationToken: cancellationToken);
    }
}
