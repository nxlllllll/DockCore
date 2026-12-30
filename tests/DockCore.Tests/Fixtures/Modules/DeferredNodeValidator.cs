using DockCore.Sdk.Modules;
using DockCore.Shared.Validation;

namespace DockCore.Tests.Fixtures.Modules;

/// <summary>Удерживает проверку узла до получения результата от теста.</summary>
internal sealed class DeferredNodeValidator(Task<ValidationError> error) : AsyncValidator<IModuleRequest>
{
    /// <summary>Запрос, переданный на проверку.</summary>
    public IModuleRequest? Request { get; private set; }

    /// <summary>Токен, с которым запущена проверка.</summary>
    public CancellationToken Token { get; private set; }

    /// <inheritdoc />
    protected override async ValueTask ValidateAsync(
        IModuleRequest request,
        ValidationContext context,
        CancellationToken cancellationToken)
    {
        Request = request;
        Token = cancellationToken;
        context.AddError(error: await error.WaitAsync(cancellationToken: cancellationToken));
    }
}
