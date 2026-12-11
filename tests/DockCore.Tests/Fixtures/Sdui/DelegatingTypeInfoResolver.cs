using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace DockCore.Tests.Fixtures.Sdui;

/// <summary>
/// Тестовый кастомный <see cref="IJsonTypeInfoResolver"/>, делегирующий вызовы
/// внутреннему резолверу для проверки сохранения цепочки и идемпотентности.
/// </summary>
internal sealed class DelegatingTypeInfoResolver(IJsonTypeInfoResolver inner) : IJsonTypeInfoResolver
{
    public JsonTypeInfo? GetTypeInfo(
        Type type,
        JsonSerializerOptions options
    ) => inner.GetTypeInfo(type: type, options: options);
}
