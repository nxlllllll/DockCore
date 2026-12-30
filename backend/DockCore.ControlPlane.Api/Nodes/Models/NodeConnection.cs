namespace DockCore.ControlPlane.Api.Nodes.Models;

/// <summary>Сведения о текущем подключении агента.</summary>
internal sealed record NodeConnection
{
    /// <summary>Идентификатор подключения SignalR.</summary>
    public required ConnectionId Id { get; init; }

    /// <summary>Время регистрации подключения в UTC.</summary>
    public required DateTimeOffset RegisteredAt { get; init; }

    /// <summary>Длительность последнего успешного вызова на этом подключении.</summary>
    public TimeSpan? LastRoundTripTime { get; init; }

    /// <summary>Токен отмены, срабатывающий при разрыве транспортного подключения.</summary>
    public CancellationToken Aborted { get; init; }
}
