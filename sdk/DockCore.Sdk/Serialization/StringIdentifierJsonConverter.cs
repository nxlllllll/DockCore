using System.Text.Json;
using System.Text.Json.Serialization;
using DockCore.Sdk.Identifiers;

namespace DockCore.Sdk.Serialization;

/// <summary>Сохраняет строковое представление идентификатора в JSON.</summary>
internal sealed class StringIdentifierJsonConverter<TIdentifier>(Func<string, TIdentifier> create)
    : JsonConverter<TIdentifier> where TIdentifier : StringIdentifier
{
    /// <inheritdoc />
    public override TIdentifier Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
            throw new JsonException(message: $"Expected a string for {typeToConvert.Name}.");

        try
        {
            return create(arg: reader.GetString()!);
        }
        catch (ArgumentException exception)
        {
            throw new JsonException(message: $"Invalid {typeToConvert.Name}.", innerException: exception);
        }
    }

    /// <inheritdoc />
    public override void Write(
        Utf8JsonWriter writer,
        TIdentifier value,
        JsonSerializerOptions options
    ) => writer.WriteStringValue(value: value.Value);
}
