using System.Collections.Immutable;
using DockCore.Sdk.Identifiers;
using DockCore.Shared.Transport;

namespace DockCore.ControlPlane.Api.Nodes.Models;

/// <summary>Снимок зарегистрированного узла и его подключения.</summary>
internal sealed record RegisteredNode
{
    /// <summary>Идентификатор узла из аутентифицированного подключения.</summary>
    public required NodeId Id { get; init; }

    /// <summary>Последние сведения об узле.</summary>
    public required NodeInfo Info { get; init; }

    /// <summary>Модули и их состояния на момент регистрации.</summary>
    public required ImmutableArray<ModuleInfo> Modules { get; init; }

    /// <summary>Активное подключение или null, если узел отключён.</summary>
    public required NodeConnection? Connection { get; init; }

    /// <summary>Признак активного подключения агента.</summary>
    public bool IsOnline => Connection is not null;
}
