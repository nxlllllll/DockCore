using DockCore.Sdk.Errors;
using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Serialization;

namespace DockCore.Shared.Errors;

/// <summary>Не удалось получить корректный ответ агента.</summary>
[ErrorCode(code: OperationErrorCodes.AgentInvocationFailed)]
[JsonMappedBy<AgentInvocationFailedErrorContract>]
public sealed partial record AgentInvocationFailedError : OperationError
{
    /// <summary>Создаёт ошибку с кодом из атрибута типа.</summary>
    public partial AgentInvocationFailedError();

    /// <summary>Идентификатор запрошенного узла.</summary>
    public required NodeId NodeId { get; init; }

    /// <inheritdoc />
    public override string Message => "Agent invocation failed.";
}
