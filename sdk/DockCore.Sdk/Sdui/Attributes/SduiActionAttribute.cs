namespace DockCore.Sdk.Sdui.Attributes;

/// <summary>
/// Помечает конкретный подтип <see cref="Actions.SduiAction"/>
/// значением JSON-дискриминатора <c>"type"</c>.
/// </summary>
[AttributeUsage(validOn: AttributeTargets.Class, Inherited = false)]
public sealed class SduiActionAttribute(string typeName) : SduiTypeAttribute(typeName: typeName);
