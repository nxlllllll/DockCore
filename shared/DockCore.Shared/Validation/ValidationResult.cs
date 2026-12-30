using System.Collections.Immutable;

namespace DockCore.Shared.Validation;

/// <summary>Неизменяемый результат проверки запроса.</summary>
public sealed class ValidationResult
{
    /// <summary>Успешная проверка без ошибок.</summary>
    public static ValidationResult Success { get; } = new ValidationResult(errors: []);

    /// <summary>Ошибки в порядке выполнения правил.</summary>
    public ImmutableArray<ValidationError> Errors { get; }

    /// <summary>Все правила выполнены успешно.</summary>
    public bool IsValid => Errors.IsEmpty;

    private ValidationResult(ImmutableArray<ValidationError> errors)
        => Errors = errors;

    /// <summary>Фиксирует одну или несколько ошибок проверки.</summary>
    public static ValidationResult Failure(params ReadOnlySpan<ValidationError> errors)
    {
        EnsureErrors(errors: errors);
        return new ValidationResult(errors: [.. errors]);
    }

    internal static void EnsureErrors(ReadOnlySpan<ValidationError> errors)
    {
        if (errors.IsEmpty)
            throw new ArgumentException(message: "At least one error is required.", paramName: nameof(errors));

        foreach (ValidationError error in errors)
            ArgumentNullException.ThrowIfNull(argument: error, paramName: nameof(errors));
    }
}
