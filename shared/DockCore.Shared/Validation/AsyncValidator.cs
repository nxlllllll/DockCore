namespace DockCore.Shared.Validation;

/// <summary>Выполняет асинхронные правила в отдельном контексте для каждого запроса.</summary>
public abstract class AsyncValidator<TRequest> : IValidator<TRequest>
{
    /// <inheritdoc />
    public async ValueTask<ValidationResult> ValidateAsync(
        TRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(argument: request);
        cancellationToken.ThrowIfCancellationRequested();

        ValidationContext context = new ValidationContext();
        await ValidateAsync(request: request, context: context, cancellationToken: cancellationToken);
        return context.Build();
    }

    /// <summary>Проверяет запрос и добавляет ошибки в контекст текущего вызова.</summary>
    protected abstract ValueTask ValidateAsync(
        TRequest request,
        ValidationContext context,
        CancellationToken cancellationToken
    );
}
