namespace DockCore.Sdk.Modules.Errors;

/// <summary>Стабильные коды встроенных ошибок. Плагины могут определять собственные коды.</summary>
public static class ModuleErrorCodes
{
    /// <summary>Модуль не поддерживает команду.</summary>
    public const string UnknownCommand = "unknown_command";

    /// <summary>Аргументы команды некорректны.</summary>
    public const string InvalidPayload = "invalid_payload";

    /// <summary>Сбой выполнения команды.</summary>
    public const string ExecutionFailed = "execution_failed";

    /// <summary>Требуется подтверждение команды.</summary>
    public const string ConfirmationRequired = "confirmation_required";
}
