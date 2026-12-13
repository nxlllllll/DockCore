using DockCore.Sdk.Modules.Enums;

namespace DockCore.Sdk.Modules.Results;

/// <summary>Ошибка вызова команды, не поддерживаемой данным модулем.</summary>
public sealed class UnknownCommandResult : ModuleActionFailedResult
{
    internal UnknownCommandResult() { }

    /// <summary>Имя команды, переданной модулю.</summary>
    public required string Command { get; init; }

    /// <summary>Идентификатор модуля, отклонившего команду, если известен.</summary>
    public string? ModuleId { get; init; }

    /// <inheritdoc />
    public override ModuleErrorCode ErrorCode => ModuleErrorCode.UnknownCommand;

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
