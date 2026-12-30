using DockCore.Sdk.Errors;
using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Serialization;

namespace DockCore.Shared.Errors;

/// <summary>Агент не ответил за отведённое время.</summary>
[ErrorCode(code: OperationErrorCodes.AgentTimeout)]
[JsonMappedBy<AgentTimeoutErrorContract>]
public sealed partial record AgentTimeoutError : OperationError
{
    /// <summary>Создаёт ошибку с кодом из атрибута типа.</summary>
    public partial AgentTimeoutError();

    /// <summary>Идентификатор запрошенного узла.</summary>
    public required NodeId NodeId { get; init; }

    /// <inheritdoc />
    public override string Message => "Agent response timed out.";
}
