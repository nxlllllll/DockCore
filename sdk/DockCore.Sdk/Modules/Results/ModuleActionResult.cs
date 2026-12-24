using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Modules.Errors;
using DockCore.Sdk.Sdui.Models;

namespace DockCore.Sdk.Modules.Results;

/// <summary>
/// Результат выполнения команды модуля: успех
/// (<see cref="ModuleActionSuccessResult"/>) или ошибка
/// (<see cref="ModuleActionFailedResult"/>).
/// </summary>
public abstract class ModuleActionResult
{
    private protected ModuleActionResult() { }

    /// <summary>Создаёт успешный результат с обновлённым SDUI-экраном.</summary>
    public static ModuleActionSuccessResult Success(SduiScreen screen, string? message = null)
    {
        ArgumentNullException.ThrowIfNull(argument: screen);

        return new ModuleActionSuccessResult
        {
            Screen = screen,
            Message = message,
        };
    }

    /// <summary>Создаёт ошибку неподдерживаемой команды модуля.</summary>
    public static ModuleActionFailedResult UnknownCommand(string command, ModuleId? moduleId = null)
    {
        ArgumentNullException.ThrowIfNull(argument: command);

        return Failure(error: new UnknownCommandError { Command = command, ModuleId = moduleId });
    }

    /// <summary>Создаёт ошибку некорректного payload команды.</summary>
    public static ModuleActionFailedResult InvalidPayload(string reason, string? fieldName = null)
    {
        ArgumentNullException.ThrowIfNull(argument: reason);

        return Failure(error: new InvalidPayloadError { FieldName = fieldName, Reason = reason });
    }

    /// <summary>Создаёт ошибку отсутствующего или неверного подтверждения.</summary>
    public static ModuleActionFailedResult ConfirmationRequired(
        string requiredInput,
        string? providedInput = null)
    {
        ConfirmationRequiredError error = new ConfirmationRequiredError { RequiredInput = requiredInput };

        string? message = null;
        if (!String.IsNullOrEmpty(value: providedInput))
            message = $"Confirmation mismatch: expected '{requiredInput}', got '{providedInput}'.";

        return new ModuleActionFailedResult(error: error, message: message);
    }

    /// <summary>Создаёт ошибку сбоя выполнения операции модулем.</summary>
    public static ModuleActionFailedResult ExecutionFailed(
        string operation,
        string reason,
        Exception? exception = null)
    {
        ArgumentNullException.ThrowIfNull(argument: operation);
        ArgumentNullException.ThrowIfNull(argument: reason);

        return new ModuleActionFailedResult(
            error: new ExecutionFailedError { Operation = operation, Reason = reason },
            exception: exception
        );
    }

    /// <summary>Возвращает ошибку, определённую модулем.</summary>
    public static ModuleActionFailedResult Failure(ModuleError error)
    {
        ArgumentNullException.ThrowIfNull(argument: error);
        return new ModuleActionFailedResult(error: error);
    }
}
