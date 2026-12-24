using System.Text.Json;
using System.Text.Json.Serialization;

namespace DockCore.Sdk.Serialization;

/// <summary>Выбирает правила чтения и записи по наличию атрибута Flags.</summary>
internal sealed class EnumJsonConverterFactory : JsonConverterFactory
{
    private static readonly JsonStringEnumConverter Strings = new JsonStringEnumConverter(
        namingPolicy: JsonNamingPolicy.CamelCase,
        allowIntegerValues: false
    );

    /// <inheritdoc />
    public override bool CanConvert(Type typeToConvert)
        => typeToConvert.IsEnum;

    /// <inheritdoc />
    public override JsonConverter CreateConverter(
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        Type converter = typeof(SingleValueEnumJsonConverter<>);
        if (typeToConvert.IsDefined(attributeType: typeof(FlagsAttribute), inherit: false))
            converter = typeof(FlagsEnumJsonConverter<>);

        JsonConverter inner = Strings.CreateConverter(
            typeToConvert: typeToConvert,
            options: options
        );
        return (JsonConverter)Activator.CreateInstance(
            type: converter.MakeGenericType(typeArguments: [typeToConvert]),
            args: [inner]
        )!;
    }
}
