using DockCore.Sdk.Sdui.Attributes;

namespace DockCore.Sdk.Sdui.Nodes;

/// <summary>Тонкий горизонтальный разделитель (<c>1dp</c>).</summary>
[SduiNode(typeName: "divider")]
public sealed record DividerNode : UiNode;
