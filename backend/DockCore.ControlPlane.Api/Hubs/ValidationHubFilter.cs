using DockCore.Generated;
using DockCore.Shared.Errors;
using DockCore.Shared.Validation;
using Microsoft.AspNetCore.SignalR;

namespace DockCore.ControlPlane.Api.Hubs;

/// <summary>Проверяет запросы отмеченных методов до вызова хаба.</summary>
internal sealed class ValidationHubFilter : IHubFilter
{
    /// <inheritdoc />
    public async ValueTask<object?> InvokeMethodAsync(
        HubInvocationContext invocationContext,
        Func<HubInvocationContext, ValueTask<object?>> next)
    {
        ValidationResult result = await GeneratedValidation.ValidateAsync(
            method: invocationContext.HubMethod,
            services: invocationContext.ServiceProvider,
            arguments: invocationContext.HubMethodArguments,
            cancellationToken: invocationContext.Context.ConnectionAborted
        );
        if (result.IsValid)
            return await next(arg: invocationContext);

        return GeneratedValidation.CreateFailure(
            returnType: invocationContext.HubMethod.ReturnType,
            error: new ValidationFailedError(errors: result.Errors)
        ) ?? throw new HubException(message: result.Errors[0].Message);
    }
}
