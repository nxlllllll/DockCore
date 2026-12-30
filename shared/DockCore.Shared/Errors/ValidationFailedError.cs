using System.Collections.Immutable;
using DockCore.Sdk.Errors;
using DockCore.Sdk.Serialization;
using DockCore.Shared.Validation;

namespace DockCore.Shared.Errors;

/// <summary>Запрос нарушает одно или несколько правил валидации.</summary>
[ErrorCode(code: OperationErrorCodes.ValidationFailed)]
[JsonMappedBy<ValidationFailedErrorContract>]
public sealed partial record ValidationFailedError : OperationError
{
    private partial ValidationFailedError();

    /// <summary>Сохраняет все нарушения в порядке выполнения правил.</summary>
    public ValidationFailedError(ImmutableArray<ValidationError> errors)
        : this()
    {
        ValidationResult.EnsureErrors(errors: errors.AsSpan());
        Errors = errors;
    }

    /// <summary>Нарушения правил валидации.</summary>
    public ImmutableArray<ValidationError> Errors { get; }

    /// <inheritdoc />
    public override string Message => "Request validation failed.";
}
