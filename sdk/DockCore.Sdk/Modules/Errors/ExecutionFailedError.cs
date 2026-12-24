using DockCore.Sdk.Errors;
using DockCore.Sdk.Serialization;

namespace DockCore.Sdk.Modules.Errors;

/// <summary>Модуль не смог выполнить операцию.</summary>
[ErrorCode(code: ModuleErrorCodes.ExecutionFailed)]
[JsonMappedBy<ExecutionFailedErrorContract>]
public record ExecutionFailedError : ModuleError
{
    /// <summary>Название операции.</summary>
    public required string Operation { get; init; }

    /// <summary>Описание причины сбоя без внутренних данных исключения.</summary>
    public required string Reason { get; init; }

    /// <inheritdoc />
    public override string Message => $"Operation '{Operation}' failed: {Reason}";
}
