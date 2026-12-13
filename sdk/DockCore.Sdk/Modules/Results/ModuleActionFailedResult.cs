using DockCore.Sdk.Modules.Enums;

namespace DockCore.Sdk.Modules.Results;

/// <summary>
/// Базовый ошибочный результат выполнения команды модуля с типизированным кодом
/// и структурированным описанием причины.
/// </summary>
public abstract class ModuleActionFailedResult : ModuleActionResult
{
    private protected ModuleActionFailedResult() { }

    /// <summary>Типизированный код причины ошибки.</summary>
    public abstract ModuleErrorCode ErrorCode { get; }

    /// <summary>Сформированное читаемое описание ошибки.</summary>
    public abstract string Message { get; }
}
