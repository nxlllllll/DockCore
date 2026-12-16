using DockCore.Sdk.Errors;

namespace DockCore.Sdk.Modules.Errors;

/// <summary>Модуль не поддерживает запрошенную команду.</summary>
[ErrorCode(code: "unknown_command")]
public record UnknownCommandError : ModuleError
{
    /// <summary>Имя запрошенной команды.</summary>
    public required string Command { get; init; }

    /// <summary>Идентификатор модуля, если он известен.</summary>
    public string? ModuleId { get; init; }

    /// <inheritdoc />
    public override string Message
    {
        get
        {
            if (String.IsNullOrWhiteSpace(value: ModuleId))
                return $"Command '{Command}' is not supported by this module.";

            return $"Command '{Command}' is not supported by module '{ModuleId}'.";
        }
    }
}
