using DockCore.Sdk.Sdui.Attributes;

namespace DockCore.Tests.Fixtures.Sdui;

/// <summary>
/// Второй тестовый подтип с дублирующимся дискриминатором <c>"DUP"</c>
/// для проверки регистронезависимости.
/// </summary>
[SduiNode(typeName: "DUP")]
internal sealed record DuplicateSecondNode : TestBaseNode;
