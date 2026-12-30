using DockCore.ControlPlane.Api.Nodes;
using DockCore.Shared.Errors;
using DockCore.Shared.Pipelines;
using DockCore.Shared.Results;
using ZLogger;

namespace DockCore.ControlPlane.Api.Hubs.Agents.Pipeline;

/// <summary>Переводит транспортные и сериализационные сбои SignalR в ошибки доставки.</summary>
internal sealed class AgentCallExceptionMiddleware(
    INodeRegistry registry,
    ILogger<AgentCallExceptionMiddleware> logger
) : IPipelineMiddleware<ResolvedAgentCall, AgentCallResult>
{
    /// <inheritdoc />
    public async Task<AgentCallResult> InvokeAsync(
        ResolvedAgentCall input,
        IRequestHandler<ResolvedAgentCall, AgentCallResult> next,
        CancellationToken cancellationToken)
    {
        try
        {
            return await next.HandleAsync(input: input, cancellationToken: cancellationToken);
        }
        catch (Exception error) when (AgentCallExceptions.IsDeliveryFailure(error: error))
        {
            cancellationToken.ThrowIfCancellationRequested();
            logger.ZLogWarning(message:
                $"Agent call {input.Request.Method.Name} to " +
                $"{input.NodeId} failed ({error.GetType().Name})."
            );
            return MapFailure(error: error, call: input);
        }
    }

    private AgentCallResult MapFailure(Exception error, ResolvedAgentCall call)
    {
        if (IsConnectionLost(error: error, call: call))
            return new AgentConnectionLostError { NodeId = call.NodeId };

        return new AgentInvocationFailedError { NodeId = call.NodeId };
    }

    private bool IsConnectionLost(
        Exception error,
        ResolvedAgentCall call
    ) => call.Connection.Aborted.IsCancellationRequested ||
        error is IOException or OperationCanceledException ||
        registry.Find(nodeId: call.NodeId)?.Connection?.Id != call.Connection.Id;
}
