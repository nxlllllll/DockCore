using DockCore.Shared;
using DockCore.Shared.Errors;
using DockCore.Shared.Pipelines;
using DockCore.Shared.Results;
using Microsoft.Extensions.Options;

namespace DockCore.ControlPlane.Api.Hubs.Agents.Pipeline;

/// <summary>
/// Ограничивает время ожидания ответа агента и отделяет таймаут от отмены вызывающего.
/// </summary>
internal sealed class AgentCallTimeoutMiddleware(
    IOptions<AgentClientOptions> options,
    TimeProvider timeProvider
) : IPipelineMiddleware<ResolvedAgentCall, AgentCallResult>
{
    /// <inheritdoc />
    public async Task<AgentCallResult> InvokeAsync(
        ResolvedAgentCall input,
        IRequestHandler<ResolvedAgentCall, AgentCallResult> next,
        CancellationToken cancellationToken)
    {
        TimeSpan duration = input.Request.Method.Timeout ?? options.Value.RequestTimeout;
        using TimeoutScope timeout = cancellationToken.WithTimeout(
            delay: duration,
            timeProvider: timeProvider
        );

        try
        {
            return await next.HandleAsync(input: input, cancellationToken: timeout.Token);
        }
        catch (Exception error) when (IsTimedOut(error: error, timeout: timeout))
        {
            return new AgentTimeoutError { NodeId = input.NodeId };
        }
    }

    private static bool IsTimedOut(Exception error, TimeoutScope timeout)
        => timeout.IsTimedOut && AgentCallExceptions.IsDeliveryFailure(error: error);
}
