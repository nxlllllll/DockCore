using DockCore.Sdk.Sdui.Attributes;
using DockCore.Sdk.Sdui.Enums;

namespace DockCore.Sdk.Sdui.Nodes;

/// <summary>
/// Горизонтальный контейнер расположения дочерних UI-нод
/// с отступом и выравниванием.
/// </summary>
[SduiNode(typeName: "row")]
public sealed record RowNode : UiNode
{
    public int? Spacing { get; init; }

    public SduiRowAlign? Align { get; init; }

    public IReadOnlyList<UiNode> Children { get; init; } = [];
}
