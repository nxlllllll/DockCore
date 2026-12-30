using DockCore.Sdk.Results;
using DockCore.Sdk.Sdui.Models;

namespace DockCore.Sdk.Modules.Results;

/// <summary>Успешный результат выполнения команды модуля с актуальным SDUI-экраном.</summary>
public sealed class ModuleActionSuccessResult : ModuleActionResult, ISuccessResult
{
    internal ModuleActionSuccessResult() { }

    /// <summary>Обновлённый SDUI-экран после выполнения команды.</summary>
    public required SduiScreen Screen { get; init; }

    /// <summary>Необязательное краткое сообщение о результате (например, для тоста).</summary>
    public string? Message { get; init; }
}
