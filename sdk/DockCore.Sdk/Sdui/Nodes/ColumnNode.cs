using DockCore.Sdk.Sdui.Attributes;

namespace DockCore.Sdk.Sdui.Nodes;

/// <summary>
/// Вертикальный контейнер расположения дочерних UI-нод
/// с настраиваемым отступом.
/// </summary>
[SduiNode(typeName: "column")]
public sealed record ColumnNode : UiNode
{
    public int? Spacing { get; init; }

    public IReadOnlyList<UiNode> Children { get; init; } = [];
}
