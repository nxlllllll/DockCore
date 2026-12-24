using System.Text.Json;
using System.Text.Json.Serialization;

namespace DockCore.Sdk.Serialization;

/// <summary>Применяет одинаковые правила к значениям перечислений и ключам словарей.</summary>
internal abstract class EnumJsonConverter<TEnum>(JsonConverter<TEnum> inner)
    : JsonConverter<TEnum> where TEnum : struct, Enum
{
    /// <inheritdoc />
    public sealed override TEnum Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        ValidateInput(reader: ref reader);
        return inner.Read(
            reader: ref reader,
            typeToConvert: typeToConvert,
            options: options
        );
    }

    /// <inheritdoc />
    public sealed override TEnum ReadAsPropertyName(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        ValidateInput(reader: ref reader);
        return inner.ReadAsPropertyName(
            reader: ref reader,
            typeToConvert: typeToConvert,
            options: options
        );
    }

    /// <inheritdoc />
    public sealed override void Write(
        Utf8JsonWriter writer,
        TEnum value,
        JsonSerializerOptions options)
    {
        if (FormatCombination(value: value) is { } names)
            writer.WriteStringValue(value: names);
        else
            inner.Write(writer: writer, value: value, options: options);
    }

    /// <inheritdoc />
    public sealed override void WriteAsPropertyName(
        Utf8JsonWriter writer,
        TEnum value,
        JsonSerializerOptions options)
    {
        if (FormatCombination(value: value) is { } names)
            writer.WritePropertyName(propertyName: names);
        else
            inner.WriteAsPropertyName(writer: writer, value: value, options: options);
    }

    protected virtual void ValidateInput(ref Utf8JsonReader reader) { }

    protected virtual string? FormatCombination(TEnum value)
        => null;
}
