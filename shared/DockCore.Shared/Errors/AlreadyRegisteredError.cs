using DockCore.Sdk.Errors;
using DockCore.Sdk.Serialization;

namespace DockCore.Shared.Errors;

/// <summary>Агент повторно регистрирует узел на том же подключении.</summary>
[ErrorCode(code: OperationErrorCodes.AlreadyRegistered)]
[JsonMappedBy<AlreadyRegisteredErrorContract>]
public sealed partial record AlreadyRegisteredError : OperationError
{
    /// <summary>Создаёт ошибку повторной регистрации.</summary>
    public partial AlreadyRegisteredError();

    /// <inheritdoc />
    public override string Message => "Node is already registered on this connection.";
}
