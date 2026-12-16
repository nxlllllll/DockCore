using System.Text.Json.Serialization;
using DockCore.Sdk.Modules.Errors;

namespace DockCore.Sdk.Modules.Results;

/// <summary>Ошибка команды и локальные сведения для диагностики.</summary>
public sealed class ModuleActionFailedResult : ModuleActionResult
{
    internal ModuleActionFailedResult(
        ModuleError error,
        string? message = null,
        Exception? exception = null)
    {
        Error = error;
        Message = message ?? error.Message;
        Exception = exception;
    }

    /// <summary>Типизированная причина отказа.</summary>
    public ModuleError Error { get; }

    /// <summary>Сообщение для локальной диагностики.</summary>
    [JsonIgnore]
    public string Message { get; }

    /// <summary>Исходное исключение, если операция завершилась сбоем.</summary>
    [JsonIgnore]
    public Exception? Exception { get; }
}
