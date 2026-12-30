using DockCore.Shared.Validation;

namespace DockCore.Tests.Fixtures.Validation;

/// <summary>Добавляет ошибку перед ожиданием, чтобы проверить изоляцию одновременных вызовов.</summary>
internal sealed class DeferredValidator(Task resume) : AsyncValidator<ValidationError>
{
    /// <summary>Токен, полученный последним вызовом правила.</summary>
    public CancellationToken? Token { get; private set; }

    /// <inheritdoc />
    protected override async ValueTask ValidateAsync(
        ValidationError request,
        ValidationContext context,
        CancellationToken cancellationToken)
    {
        Token = cancellationToken;
        context.AddError(error: request);
        await resume.WaitAsync(cancellationToken: cancellationToken);
    }
}
