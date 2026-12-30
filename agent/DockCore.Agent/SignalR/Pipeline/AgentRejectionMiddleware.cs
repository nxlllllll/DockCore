using System.Net;
using DockCore.Sdk.Results;
using DockCore.Shared.Errors;
using DockCore.Shared.Pipelines;
using DockCore.Shared.Results;
using DockCore.Shared.Validation;
using Microsoft.Extensions.Options;
using ZLogger;

namespace DockCore.Agent.SignalR.Pipeline;

/// <summary>
/// Отслеживает подряд идущие отказы хаба и останавливает агент после исчерпания попыток.
/// </summary>
internal sealed class AgentRejectionMiddleware(
    IOptions<AgentHubOptions> options,
    ILogger<AgentRejectionMiddleware> logger
) : IPipelineMiddleware<AgentHubConnection, RegisterNodeResult>
{
    private int _consecutiveRejections;

    /// <inheritdoc />
    public async Task<RegisterNodeResult> InvokeAsync(
        AgentHubConnection input,
        IRequestHandler<AgentHubConnection, RegisterNodeResult> next,
        CancellationToken cancellationToken)
    {
        RegisterNodeResult result;
        try
        {
            result = await next.HandleAsync(input: input, cancellationToken: cancellationToken);
        }
        catch (HttpRequestException error) when (IsAccessDenied(error: error))
        {
            HandleAccessDenied(error: error, attempt: ++_consecutiveRejections);
            throw;
        }

        if (result.IsFailure)
            HandleRegistrationRejected(result: result, attempt: ++_consecutiveRejections);

        _consecutiveRejections = 0;
        return result;
    }

    private void HandleAccessDenied(HttpRequestException error, int attempt)
    {
        HttpStatusCode status = error.StatusCode!.Value;
        int limit = options.Value.MaxRejectionAttempts;
        if (attempt < limit)
        {
            logger.ZLogWarning(message: $"Agent hub access denied (HTTP {status}), attempt {attempt} of {limit}.");
            return;
        }

        logger.ZLogError(message: $"Agent hub access denied (HTTP {status}) after {attempt} attempts. Stopping agent.");
        throw new AgentHubRejectedException(
            message: $"Agent hub access denied (HTTP {status}).",
            statusCode: status,
            innerException: error
        );
    }

    private void HandleRegistrationRejected(RegisterNodeResult result, int attempt)
    {
        result.When
            .Failure<OperationError>(action: LogRejection)
            .Failure<ValidationFailedError>(action: LogValidationErrors);

        int limit = options.Value.MaxRejectionAttempts;
        if (attempt < limit)
            throw new InvalidOperationException(message: $"Node registration rejected, attempt {attempt} of {limit}.");

        throw new AgentHubRejectedException(message: $"Node registration rejected after {attempt} attempts.");
    }

    private void LogRejection(OperationError error)
    {
        string code = error.Code.ReplaceLineEndings(replacementText: " ");
        string message = error.Message.ReplaceLineEndings(replacementText: " ");
        logger.ZLogError(message: $"Node registration rejected ({code}): {message}");
    }

    private void LogValidationErrors(ValidationFailedError validation)
    {
        foreach (ValidationError issue in validation.Errors)
        {
            string field = issue.PropertyName ?? "request";
            string detail = $"{field} ({issue.Code}): {issue.Message}".ReplaceLineEndings(replacementText: " ");
            logger.ZLogError(message: $"Registration validation failed: {detail}");
        }
    }

    private static bool IsAccessDenied(HttpRequestException error)
        => error.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden;
}
