using DockCore.Sdk.Errors;
using DockCore.Sdk.Serialization;

namespace DockCore.Sdk.Modules.Errors;

/// <summary>Подтверждение команды отсутствует или не совпадает с ожидаемым.</summary>
[ErrorCode(code: ModuleErrorCodes.ConfirmationRequired)]
[JsonMappedBy<ConfirmationRequiredErrorContract>]
public record ConfirmationRequiredError : ModuleError
{
    /// <summary>Непустой текст, который нужно ввести для подтверждения.</summary>
    public required string RequiredInput
    {
        get;
        init
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(argument: value);
            field = value;
        }
    }

    /// <inheritdoc />
    public override string Message => $"Confirmation is required: enter '{RequiredInput}'.";
}
