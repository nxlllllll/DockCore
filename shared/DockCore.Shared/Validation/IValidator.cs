namespace DockCore.Shared.Validation;

/// <summary>Проверяет запрос и возвращает все обнаруженные ошибки.</summary>
public interface IValidator<TRequest>
{
    /// <summary>Выполняет правила проверки запроса.</summary>
    ValueTask<ValidationResult> ValidateAsync(TRequest request, CancellationToken cancellationToken);
}
