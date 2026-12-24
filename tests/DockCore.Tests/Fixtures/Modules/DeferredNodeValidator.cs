using DockCore.Sdk.Modules;
using DockCore.Shared.Pipelines;
using DockCore.Shared.Transport.Errors;

namespace DockCore.Tests.Fixtures.Modules;

/// <summary>Удерживает проверку узла до получения результата от теста.</summary>
internal sealed class DeferredNodeValidator(Task<NodeMismatchError?> result)
    : IValidator<IModuleRequest, NodeMismatchError>
{
    /// <summary>Запрос, переданный на проверку.</summary>
    public IModuleRequest? Request { get; private set; }

    /// <summary>Токен, с которым запущена проверка.</summary>
    public CancellationToken Token { get; private set; }

    /// <inheritdoc />
    public async ValueTask<NodeMismatchError?> ValidateAsync(
        IModuleRequest request,
        CancellationToken cancellationToken)
    {
        Request = request;
        Token = cancellationToken;
        return await result.WaitAsync(cancellationToken: cancellationToken);
    }
}
