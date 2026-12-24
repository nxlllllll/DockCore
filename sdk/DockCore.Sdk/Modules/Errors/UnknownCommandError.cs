using DockCore.Sdk.Errors;
using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Serialization;

namespace DockCore.Sdk.Modules.Errors;

/// <summary>Модуль не поддерживает запрошенную команду.</summary>
[ErrorCode(code: ModuleErrorCodes.UnknownCommand)]
[JsonMappedBy<UnknownCommandErrorContract>]
public record UnknownCommandError : ModuleError
{
    /// <summary>Имя запрошенной команды.</summary>
    public required string Command { get; init; }

    /// <summary>Идентификатор модуля, если он известен.</summary>
    public ModuleId? ModuleId { get; init; }

    /// <inheritdoc />
    public override string Message
    {
        get
        {
            if (ModuleId is null)
                return $"Command '{Command}' is not supported by this module.";

            return $"Command '{Command}' is not supported by module '{ModuleId}'.";
        }
    }
}
