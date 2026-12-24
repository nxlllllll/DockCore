using DockCore.Sdk.Errors;
using DockCore.Sdk.Serialization;

namespace DockCore.Sdk.Modules.Errors;

/// <summary>Аргументы команды не прошли проверку.</summary>
[ErrorCode(code: ModuleErrorCodes.InvalidPayload)]
[JsonMappedBy<InvalidPayloadErrorContract>]
public record InvalidPayloadError : ModuleError
{
    /// <summary>Причина отклонения аргументов.</summary>
    public required string Reason { get; init; }

    /// <summary>Имя поля, если ошибка относится к конкретному аргументу.</summary>
    public string? FieldName { get; init; }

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
