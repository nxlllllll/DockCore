using DockCore.Sdk.Identifiers;

namespace DockCore.Agent.Authentication;

/// <summary>Предоставляет учётные данные узла на время работы агента.</summary>
internal interface INodeCredentialsProvider
{
    /// <summary>Назначенный сервером идентификатор узла.</summary>
    NodeId NodeId { get; }

    /// <summary>Возвращает токен для подключения SignalR.</summary>
    Task<string?> GetAccessTokenAsync();
}
