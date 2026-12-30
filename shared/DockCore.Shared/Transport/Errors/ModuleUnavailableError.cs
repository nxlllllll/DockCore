using DockCore.Sdk.Errors;
using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Modules.Errors;
using DockCore.Sdk.Serialization;

namespace DockCore.Shared.Transport.Errors;

/// <summary>Модуль зарегистрирован на узле, но не принимает запросы.</summary>
[ErrorCode(code: TransportErrorCodes.ModuleUnavailable)]
[JsonMappedBy<ModuleUnavailableErrorContract>]
public sealed partial record ModuleUnavailableError : ModuleError
{
    /// <summary>Создаёт ошибку с кодом из атрибута типа.</summary>
    public partial ModuleUnavailableError();

    /// <summary>Идентификатор модуля из запроса.</summary>
    public required ModuleId ModuleId { get; init; }

    /// <summary>Состояние модуля в момент отказа.</summary>
    public required ModuleState State { get; init; }

    /// <inheritdoc />
    public override string Message => "Module is unavailable.";
}
