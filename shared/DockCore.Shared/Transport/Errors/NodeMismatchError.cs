using DockCore.Sdk.Errors;
using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Modules.Errors;
using DockCore.Sdk.Serialization;

namespace DockCore.Shared.Transport.Errors;

/// <summary>Агент получил запрос, адресованный другому узлу.</summary>
[ErrorCode(code: TransportErrorCodes.NodeMismatch)]
[JsonMappedBy<NodeMismatchErrorContract>]
public sealed partial record NodeMismatchError : ModuleError
{
    /// <summary>Создаёт ошибку с кодом из атрибута типа.</summary>
    public partial NodeMismatchError();

    /// <summary>Идентификатор целевого узла из запроса.</summary>
    public required NodeId NodeId { get; init; }

    /// <inheritdoc />
    public override string Message => "Request targets another node.";
}
