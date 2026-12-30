using DockCore.ControlPlane.Api.Nodes.Models;
using DockCore.Sdk.Identifiers;

namespace DockCore.ControlPlane.Api.Nodes;

/// <summary>Хранит последние сведения об узлах до завершения работы Control Plane.</summary>
internal interface INodeRegistry
{
    /// <summary>Снимки всех известных узлов, включая отключённые.</summary>
    IReadOnlyCollection<RegisteredNode> Nodes { get; }

    /// <summary>Возвращает снимок узла или null для неизвестного идентификатора.</summary>
    RegisteredNode? Find(NodeId nodeId);

    /// <summary>Регистрирует узел, заменяя сведения о предыдущем подключении.</summary>
    void Register(RegisteredNode node);

    /// <summary>Отключает узел, только если подключение ещё актуально.</summary>
    bool Disconnect(NodeId nodeId, ConnectionId connectionId);

    /// <summary>Сохраняет измерение только для текущего подключения.</summary>
    bool RecordRoundTripTime(NodeId nodeId, RoundTripMeasurement measurement);
}
