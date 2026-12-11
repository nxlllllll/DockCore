using DockCore.Sdk.Sdui.Attributes;

namespace DockCore.Tests.Fixtures.Sdui;

/// <summary>
/// Незапечатанный тестовый подтип для проверки требования <c>sealed</c>
/// на конкретных SDUI-нодах.
/// </summary>
[SduiNode(typeName: "unsealed")]
internal record UnsealedNode : TestBaseNode;
