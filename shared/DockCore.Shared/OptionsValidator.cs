using System.Runtime.CompilerServices;
using Microsoft.Extensions.Options;

namespace DockCore.Shared;

/// <summary>Базовый валидатор настроек с форматированием ошибок по имени секции и свойства.</summary>
public abstract class OptionsValidator<TOptions> : IValidateOptions<TOptions>
    where TOptions : class
{
    /// <summary>Имя секции конфигурации для сообщений об ошибках.</summary>
    protected abstract string SectionName { get; }

    /// <inheritdoc />
    public ValidateOptionsResult Validate(
        string? name,
        TOptions options
    ) => Validate(options: options);

    /// <summary>Проверяет экземпляр настроек и возвращает результат валидации.</summary>
    protected abstract ValidateOptionsResult Validate(TOptions options);

    /// <summary>Формирует ошибку валидации, извлекая имя свойства из выражения аргумента.</summary>
    protected ValidateOptionsResult ReportError<TValue>(
        TValue value,
        string reason,
        [CallerArgumentExpression(parameterName: nameof(value))] string expression = "")
    {
        _ = value;
        int dot = expression.LastIndexOf(value: '.');
        string property = expression;
        if (dot >= 0)
            property = expression[(dot + 1)..];

        return ValidateOptionsResult.Fail(failureMessage: $"{SectionName}:{property} {reason}.");
    }
}
