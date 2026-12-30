using DockCore.Sdk.Errors;
using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Serialization;

namespace DockCore.Shared.Errors;

/// <summary>Во время вызова агент отключился или сменил подключение.</summary>
[ErrorCode(code: OperationErrorCodes.AgentConnectionLost)]
[JsonMappedBy<AgentConnectionLostErrorContract>]
public sealed partial record AgentConnectionLostError : OperationError
{
    /// <summary>Создаёт ошибку с кодом из атрибута типа.</summary>
    public partial AgentConnectionLostError();

    /// <summary>Идентификатор запрошенного узла.</summary>
    public required NodeId NodeId { get; init; }

    /// <inheritdoc />
    public override string Message => "Agent connection was lost.";
}
