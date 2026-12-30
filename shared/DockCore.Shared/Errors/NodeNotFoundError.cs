using DockCore.Sdk.Errors;
using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Serialization;

namespace DockCore.Shared.Errors;

/// <summary>Узел не зарегистрирован в Control Plane.</summary>
[ErrorCode(code: OperationErrorCodes.NodeNotFound)]
[JsonMappedBy<NodeNotFoundErrorContract>]
public sealed partial record NodeNotFoundError : OperationError
{
    /// <summary>Создаёт ошибку с кодом из атрибута типа.</summary>
    public partial NodeNotFoundError();

    /// <summary>Идентификатор запрошенного узла.</summary>
    public required NodeId NodeId { get; init; }

    /// <inheritdoc />
    public override string Message => "Node not found.";
}
