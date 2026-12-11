using DockCore.Sdk.Sdui.Attributes;

namespace DockCore.Sdk.Sdui.Nodes;

/// <summary>
/// Структурированная строка «ключ — значение»
/// с опциональным моноширинным выводом и копированием.
/// </summary>
[SduiNode(typeName: "key_value")]
public sealed record KeyValueNode : UiNode
{
    public required string Label { get; init; }

    public required string Value { get; init; }

    public bool Monospace { get; init; }

    public bool Copyable { get; init; }
}
