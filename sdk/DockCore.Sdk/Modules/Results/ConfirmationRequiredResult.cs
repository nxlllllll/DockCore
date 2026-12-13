using DockCore.Sdk.Modules.Enums;

namespace DockCore.Sdk.Modules.Results;

/// <summary>Ошибка отсутствующего или несовпадающего подтверждения опасной команды.</summary>
public sealed class ConfirmationRequiredResult : ModuleActionFailedResult
{
    internal ConfirmationRequiredResult() { }

    /// <summary>Ожидаемый текст подтверждения для выполнения операции.</summary>
    public required string RequiredInput { get; init; }

    /// <summary>Фактический текст подтверждения, переданный клиентом, если был указан.</summary>
    public string? ProvidedInput { get; init; }

    /// <inheritdoc />
    public override ModuleErrorCode ErrorCode => ModuleErrorCode.ConfirmationRequired;

    /// <inheritdoc />
    public override string Message
    {
        get
        {
            if (String.IsNullOrEmpty(value: ProvidedInput))
                return $"Confirmation is required: enter '{RequiredInput}'.";

            return $"Confirmation mismatch: expected '{RequiredInput}', got '{ProvidedInput}'.";
        }
    }
}
