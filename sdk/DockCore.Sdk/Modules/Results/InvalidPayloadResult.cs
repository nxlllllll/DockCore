using DockCore.Sdk.Modules.Enums;

namespace DockCore.Sdk.Modules.Results;

/// <summary>Ошибка некорректных или отсутствующих аргументов payload команды.</summary>
public sealed class InvalidPayloadResult : ModuleActionFailedResult
{
    internal InvalidPayloadResult() { }

    /// <summary>Имя поля payload, не прошедшего валидацию, если применимо.</summary>
    public string? FieldName { get; init; }

    /// <summary>Причина отклонения payload.</summary>
    public required string Reason { get; init; }

    /// <inheritdoc />
    public override ModuleErrorCode ErrorCode => ModuleErrorCode.InvalidPayload;

    /// <inheritdoc />
    public override string Message
    {
        get
        {
            if (String.IsNullOrWhiteSpace(value: FieldName))
                return $"Invalid payload: {Reason}";

            return $"Invalid payload field '{FieldName}': {Reason}";
        }
    }
}
