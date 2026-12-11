using DockCore.Sdk.Sdui.Attributes;

namespace DockCore.Tests.Fixtures.Sdui;

/// <summary>Дочерний тестовый тип для <see cref="ForbiddenBaseWithDerivedAttr"/>.</summary>
[SduiNode(typeName: "child")]
internal sealed record ForbiddenChildNode : ForbiddenBaseWithDerivedAttr;
