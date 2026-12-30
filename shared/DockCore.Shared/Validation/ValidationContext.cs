using System.Runtime.InteropServices;

namespace DockCore.Shared.Validation;

/// <summary>Собирает ошибки одного вызова валидатора.</summary>
public sealed class ValidationContext
{
    private List<ValidationError>? _errors;

    internal ValidationContext() { }

    /// <summary>Добавляет ошибку в порядке выполнения правил.</summary>
    public void AddError(ValidationError error)
    {
        ArgumentNullException.ThrowIfNull(argument: error);
        _errors ??= [];
        _errors.Add(item: error);
    }

    internal ValidationResult Build()
    {
        if (_errors is null)
            return ValidationResult.Success;

        return ValidationResult.Failure(errors: CollectionsMarshal.AsSpan(list: _errors));
    }
}
