namespace DockCore.Shared.Validation;

/// <summary>Адаптирует синхронные правила к общему интерфейсу валидации.</summary>
public abstract class Validator<TRequest> : AsyncValidator<TRequest>
{
    /// <inheritdoc />
    protected sealed override ValueTask ValidateAsync(
        TRequest request,
        ValidationContext context,
        CancellationToken cancellationToken)
    {
        Validate(request: request, context: context);
        return ValueTask.CompletedTask;
    }

    /// <summary>Проверяет запрос и добавляет ошибки в контекст текущего вызова.</summary>
    protected abstract void Validate(TRequest request, ValidationContext context);
}
