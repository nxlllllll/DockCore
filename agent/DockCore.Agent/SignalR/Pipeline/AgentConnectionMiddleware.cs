using DockCore.Sdk.Results;
using DockCore.Shared.Pipelines;
using DockCore.Shared.Results;

namespace DockCore.Agent.SignalR.Pipeline;

/// <summary>Открывает соединение перед регистрацией и закрывает его при сбое или отказе.</summary>
internal sealed class AgentConnectionMiddleware
    : IPipelineMiddleware<AgentHubConnection, RegisterNodeResult>
{
    /// <inheritdoc />
    public async Task<RegisterNodeResult> InvokeAsync(
        AgentHubConnection input,
        IRequestHandler<AgentHubConnection, RegisterNodeResult> next,
        CancellationToken cancellationToken)
    {
        RegisterNodeResult result;
        try
        {
            await input.ConnectAsync(cancellationToken: cancellationToken);
            result = await next.HandleAsync(input: input, cancellationToken: cancellationToken);
        }
        catch
        {
            cancellationToken.ThrowIfCancellationRequested();
            await input.DisconnectAsync(cancellationToken: cancellationToken);
            throw;
        }

        if (result.IsFailure)
            await input.DisconnectAsync(cancellationToken: cancellationToken);

        return result;
    }
}
