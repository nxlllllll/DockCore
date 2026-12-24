using DockCore.Sdk.Modules;
using DockCore.Sdk.Modules.Results;
using DockCore.Shared.Pipelines;
using DockCore.Shared.Transport;

namespace DockCore.Agent.SignalR;

internal sealed class AgentRequestHandler<TRequest>(
    IRequestHandler<TRequest, ModuleActionResult> pipeline,
    IHostApplicationLifetime lifetime
) where TRequest : IModuleRequest
{
    /// <summary>Передаёт запрос конвейеру и возвращает результат вызова хабу.</summary>
    public async Task<AgentResponse> HandleAsync(TRequest request)
    {
        ModuleActionResult result = await pipeline.HandleAsync(
            input: request,
            cancellationToken: lifetime.ApplicationStopping
        );
        return new AgentResponse(result: result);
    }
}
