using DockCore.Sdk.Sdui.Attributes;

namespace DockCore.Tests.Fixtures.Sdui;

/// <summary>Первый тестовый подтип с дублирующимся дискриминатором <c>"dup"</c>.</summary>
[SduiNode(typeName: "dup")]
internal sealed record DuplicateFirstNode : TestBaseNode;
