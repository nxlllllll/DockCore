using System.Text.Json;
using System.Text.Json.Serialization;

namespace DockCore.Sdk.Serialization;

/// <summary>Сохраняет строковое представление идентификатора в JSON.</summary>
internal sealed class IdentifierJsonConverter<TIdentifier> : JsonConverter<TIdentifier>
    where TIdentifier : class, IParsable<TIdentifier>
{
    /// <inheritdoc />
    public override TIdentifier Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
            throw new JsonException(message: $"Expected a string for {typeToConvert.Name}.");

        if (!TIdentifier.TryParse(s: reader.GetString(), provider: null, result: out TIdentifier? id))
            throw new JsonException(message: $"Invalid {typeToConvert.Name}.");

        return id;
    }

    /// <inheritdoc />
    public override void Write(
        Utf8JsonWriter writer,
        TIdentifier value,
        JsonSerializerOptions options
    ) => writer.WriteStringValue(value: value.ToString());
}
