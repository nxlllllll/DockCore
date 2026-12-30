using DockCore.Sdk.Errors;
using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Serialization;

namespace DockCore.Shared.Errors;

/// <summary>Узел зарегистрирован, но агент отключён.</summary>
[ErrorCode(code: OperationErrorCodes.NodeOffline)]
[JsonMappedBy<NodeOfflineErrorContract>]
public sealed partial record NodeOfflineError : OperationError
{
    /// <summary>Создаёт ошибку с кодом из атрибута типа.</summary>
    public partial NodeOfflineError();

    /// <summary>Идентификатор запрошенного узла.</summary>
    public required NodeId NodeId { get; init; }

    /// <inheritdoc />
    public override string Message => "Node is offline.";
}
