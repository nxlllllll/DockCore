using System.Text.Json;
using System.Text.Json.Serialization;
using DockCore.Sdk.Errors;

namespace DockCore.Sdk.Modules.Errors;

/// <summary>Восстанавливает ошибки SDK по коду и отбрасывает неизвестные поля.</summary>
internal sealed class ModuleErrorJsonConverter : JsonConverter<ModuleError>
{
    private static readonly Dictionary<string, Type> KnownErrors = typeof(ModuleError).Assembly.GetTypes()
        .Where(predicate: type => !type.IsAbstract && type.IsSubclassOf(c: typeof(ModuleError)))
        .ToDictionary(keySelector: ErrorCodeAttribute.GetCode, comparer: StringComparer.OrdinalIgnoreCase);

    /// <inheritdoc />
    public override ModuleError Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        JsonElement json = JsonElement.ParseValue(reader: ref reader);
        if (json.ValueKind != JsonValueKind.Object)
            throw new JsonException(message: "Expected a JSON object for a module error.");

        string code = ReadString(json: json, name: "code");
        if (String.IsNullOrWhiteSpace(value: code))
            throw new JsonException(message: "Error code must not be blank.");

        if (KnownErrors.TryGetValue(key: code, value: out Type? type))
            return (ModuleError)json.Deserialize(returnType: type, options: options)!;

        string message = ReadString(json: json, name: "message");
        return new ModuleError(code: code, message: message);
    }

    /// <inheritdoc />
    public override void Write(
        Utf8JsonWriter writer,
        ModuleError value,
        JsonSerializerOptions options)
    {
        if (KnownErrors.TryGetValue(key: value.Code, value: out Type? type))
        {
            if (!type.IsInstanceOfType(o: value))
                throw new JsonException(message: $"Error code '{value.Code}' belongs to '{type.FullName}'.");

            JsonSerializer.Serialize(writer: writer, value: value, inputType: type, options: options);
            return;
        }

        writer.WriteStartObject();
        writer.WriteString(propertyName: "code", value: value.Code);
        writer.WriteString(propertyName: "message", value: value.Message);
        writer.WriteEndObject();
    }

    private static string ReadString(JsonElement json, string name)
    {
        if (!json.TryGetProperty(propertyName: name, value: out JsonElement property))
            throw new JsonException(message: $"Missing error field '{name}'.");

        if (property.ValueKind != JsonValueKind.String)
            throw new JsonException(message: $"Error field '{name}' must be a string.");

        return property.GetString()!;
    }
}
