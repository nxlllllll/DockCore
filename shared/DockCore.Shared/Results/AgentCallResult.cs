using DockCore.Sdk.Modules.Errors;
using DockCore.Sdk.Modules.Results;
using DockCore.Sdk.Results;
using DockCore.Shared.Errors;

namespace DockCore.Shared.Results;

/// <summary>Ответ модуля или причина, по которой вызов агента не состоялся.</summary>
public union AgentCallResult(
    ModuleActionSuccessResult,
    ModuleError,
    NodeNotFoundError,
    NodeOfflineError,
    AgentTimeoutError,
    AgentConnectionLostError,
    AgentInvocationFailedError
) : IResult
{
    /// <summary>Агент ответил на запрос, в том числе если модуль вернул ошибку.</summary>
    public bool HasResponse => this.Case is ModuleActionSuccessResult or ModuleError;
}
