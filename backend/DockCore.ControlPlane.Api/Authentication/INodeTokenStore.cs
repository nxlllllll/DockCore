using DockCore.Sdk.Identifiers;

namespace DockCore.ControlPlane.Api.Authentication;

/// <summary>Определяет постоянный идентификатор узла по хешу токена.</summary>
internal interface INodeTokenStore
{
    /// <summary>Возвращает узел или null, если токен неизвестен.</summary>
    ValueTask<NodeId?> ResolveAsync(string tokenHash, CancellationToken cancellationToken);
}
