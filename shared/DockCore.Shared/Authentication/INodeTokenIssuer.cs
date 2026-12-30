using DockCore.Sdk.Identifiers;

namespace DockCore.Shared.Authentication;

/// <summary>Выпускает токены текущей версии для Control Plane.</summary>
public interface INodeTokenIssuer
{
    /// <summary>Назначает новому узлу идентификатор и секрет.</summary>
    NodeToken Generate();

    /// <summary>Выпускает новый токен для существующего узла.</summary>
    NodeToken Generate(NodeId nodeId);
}
