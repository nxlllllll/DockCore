using System.Text.Json;
using System.Text.Json.Serialization;

namespace DockCore.Sdk.Sdui.Serialization;

/// <summary>JSON-конвертер для 4-компонентной версии SDUI (<c>Major.Minor.Build.Revision</c>).</summary>
public sealed class SduiContractVersionJsonConverter : JsonConverter<Version>
{
    /// <inheritdoc />
    public override Version Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
            throw new JsonException(message: "Contract version must be a JSON string.");

        string? raw = reader.GetString();
        if (!Version.TryParse(input: raw, result: out Version? parsed))
            throw new JsonException(message: $"Invalid contract version '{raw}'.");

        if (parsed.Revision >= 0)
            return parsed;

        throw new JsonException(
            message: $"Contract version '{raw}' must have four components (e.g. '1.0.0.0')."
        );
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, Version value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(argument: writer);
        ArgumentNullException.ThrowIfNull(argument: value);

        if (value.Revision < 0)
            throw new JsonException(message: $"Contract version '{value}' must have four components (e.g. '1.0.0.0').");

        writer.WriteStringValue(value: value.ToString(fieldCount: 4));
    }
}
