using Microsoft.Extensions.DependencyInjection;

namespace DockCore.Shared.Validation;

/// <summary>Выполняет выбранную генератором проверку в области сервисов текущего вызова.</summary>
public static class ValidationExecutor
{
    private static readonly ValidationResult MissingRequest = ValidationResult.Failure(
        errors: new ValidationError(Code: "missing_request", Message: "Missing request.")
    );

    /// <summary>Проверяет аргумент и передаёт типизированный запрос валидатору.</summary>
    public static async ValueTask<ValidationResult> ExecuteAsync<TRequest, TValidator>(
        IServiceProvider services,
        IReadOnlyList<object?> arguments,
        CancellationToken cancellationToken)
        where TValidator : class, IValidator<TRequest>
    {
        if (arguments is not [TRequest request])
            return MissingRequest;

        TValidator validator = services.GetRequiredService<TValidator>();
        return await validator.ValidateAsync(request: request, cancellationToken: cancellationToken);
    }
}
