namespace DockCore.Sdk.Modules.Enums;

/// <summary>Код ошибки выполнения команды модуля.</summary>
public enum ModuleErrorCode
{
    /// <summary>Модуль не поддерживает переданное имя команды.</summary>
    UnknownCommand,

    /// <summary>Переданный payload команды отсутствует или некорректен.</summary>
    InvalidPayload,

    /// <summary>
    /// Команда требует подтверждения или корректного ввода <c>confirmedInput</c> перед выполнением.
    /// </summary>
    ConfirmationRequired,

    /// <summary>Произошла ошибка во время выполнения команды модулем.</summary>
    ExecutionFailed,
}
