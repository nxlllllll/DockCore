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
    public static UnknownCommandResult UnknownCommand(string command, string? moduleId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(argument: command);

        return new UnknownCommandResult
        {
            Command = command,
            ModuleId = moduleId,
        };
    }

    /// <summary>Создаёт ошибку некорректного payload команды.</summary>
    public static InvalidPayloadResult InvalidPayload(string reason, string? fieldName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(argument: reason);

        return new InvalidPayloadResult
        {
            FieldName = fieldName,
            Reason = reason,
        };
    }

    /// <summary>Создаёт ошибку отсутствующего или неверного подтверждения.</summary>
    public static ConfirmationRequiredResult ConfirmationRequired(
        string requiredInput,
        string? providedInput = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(argument: requiredInput);

        return new ConfirmationRequiredResult
        {
            RequiredInput = requiredInput,
            ProvidedInput = providedInput,
        };
    }

    /// <summary>Создаёт ошибку сбоя выполнения операции модулем.</summary>
    public static ExecutionFailedResult ExecutionFailed(
        string operation,
        string reason,
        Exception? exception = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(argument: operation);
        ArgumentException.ThrowIfNullOrWhiteSpace(argument: reason);

        return new ExecutionFailedResult
        {
            Operation = operation,
            Reason = reason,
            Exception = exception,
        };
    }
}
