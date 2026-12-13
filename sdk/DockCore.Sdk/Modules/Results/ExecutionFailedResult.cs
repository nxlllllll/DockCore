using System.Text.Json.Serialization;
using DockCore.Sdk.Modules.Enums;

namespace DockCore.Sdk.Modules.Results;

/// <summary>Ошибка выполнения операции внутри модуля (сбой ОС, Docker, процесса).</summary>
public sealed class ExecutionFailedResult : ModuleActionFailedResult
{
    internal ExecutionFailedResult() { }

    /// <summary>Название выполняемой операции, завершившейся сбоем.</summary>
    public required string Operation { get; init; }

    /// <summary>Причина сбоя операции.</summary>
    public required string Reason { get; init; }

    /// <summary>Исходное исключение для диагностики в логах агента, если доступно.</summary>
    [JsonIgnore]
    public Exception? Exception { get; init; }

    /// <inheritdoc />
    public override ModuleErrorCode ErrorCode => ModuleErrorCode.ExecutionFailed;

    /// <inheritdoc />
    public override string Message => $"Operation '{Operation}' failed: {Reason}";
}
