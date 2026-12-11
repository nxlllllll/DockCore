namespace DockCore.Sdk.Sdui.Attributes;

/// <summary>
/// Помечает конкретный подтип <see cref="Nodes.UiNode"/>
/// значением JSON-дискриминатора <c>"type"</c>.
/// </summary>
[AttributeUsage(validOn: AttributeTargets.Class, Inherited = false)]
public sealed class SduiNodeAttribute(string typeName) : SduiTypeAttribute(typeName: typeName);
