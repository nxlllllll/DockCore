using DockCore.Sdk.Errors;
using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Modules.Errors;
using DockCore.Sdk.Serialization;

namespace DockCore.Shared.Transport.Errors;

/// <summary>На целевом узле нет запрошенного модуля.</summary>
[ErrorCode(code: TransportErrorCodes.ModuleNotFound)]
[JsonMappedBy<ModuleNotFoundErrorContract>]
public sealed partial record ModuleNotFoundError : ModuleError
{
    /// <summary>Создаёт ошибку с кодом из атрибута типа.</summary>
    public partial ModuleNotFoundError();

    /// <summary>Идентификатор модуля из запроса.</summary>
    public required ModuleId ModuleId { get; init; }

    /// <inheritdoc />
    public override string Message => "Module not found.";
}
