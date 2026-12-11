using DockCore.Sdk.Sdui.Attributes;

namespace DockCore.Tests.Fixtures.Sdui;

/// <summary>
/// Дочерний тип для <see cref="UnsealedNode"/>, подтверждающий его
/// наследование (удовлетворяет CA1852).
/// </summary>
[SduiNode(typeName: "unsealed_child")]
internal sealed record DerivedFromUnsealedNode : UnsealedNode;
