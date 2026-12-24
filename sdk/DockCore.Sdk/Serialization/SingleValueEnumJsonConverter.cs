using System.Text.Json;
using System.Text.Json.Serialization;

namespace DockCore.Sdk.Serialization;

/// <summary>Разрешает ровно одно имя для перечисления без атрибута Flags.</summary>
internal sealed class SingleValueEnumJsonConverter<TEnum>(JsonConverter<TEnum> inner)
    : EnumJsonConverter<TEnum>(inner: inner) where TEnum : struct, Enum
{
    protected override void ValidateInput(ref Utf8JsonReader reader)
    {
        if (reader.TokenType is not (JsonTokenType.String or JsonTokenType.PropertyName))
            throw new JsonException(message: $"Expected a string for {typeof(TEnum).Name}.");

        // После объединения имён результат может совпасть с другим объявленным значением.
        if (ContainsSeparator(reader: ref reader))
            throw new JsonException(message: $"Expected a single {typeof(TEnum).Name} name.");
    }

    private static bool ContainsSeparator(ref Utf8JsonReader reader)
    {
        if (reader.ValueIsEscaped || reader.HasValueSequence)
            return reader.GetString()!.Contains(value: ',');

        return reader.ValueSpan.Contains(value: (byte)',');
    }
}
