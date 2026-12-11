using System.Text.Json.Serialization;

namespace DockCore.Tests.Fixtures.Sdui;

/// <summary>
/// Тестовый базовый тип с запрещённым атрибутом
/// <see cref="JsonDerivedTypeAttribute"/>.
/// </summary>
[JsonDerivedType(derivedType: typeof(ForbiddenChildNode), typeDiscriminator: "child")]
internal abstract record ForbiddenBaseWithDerivedAttr;
