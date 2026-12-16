using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using DockCore.Sdk.Sdui.Serialization;

namespace DockCore.Sdk.Serialization;

/// <summary>Настраивает сериализацию JSON для контрактов DockCore.</summary>
public static class DockCoreJsonConfigurator
{
    private static readonly JsonStringEnumConverter EnumConverter = new JsonStringEnumConverter(
        namingPolicy: JsonNamingPolicy.CamelCase,
        allowIntegerValues: false
    );

    private static readonly SduiContractVersionJsonConverter VersionConverter = new SduiContractVersionJsonConverter();

    /// <summary>
    /// Создаёт новый экземпляр <see cref="JsonSerializerOptions"/>
    /// с настройками DockCore.
    /// </summary>
    public static JsonSerializerOptions CreateOptions()
    {
        JsonSerializerOptions options = new JsonSerializerOptions();
        Configure(options: options);
        return options;
    }

    /// <summary>
    /// Применяет настройки DockCore к существующему
    /// <see cref="JsonSerializerOptions"/>. Вызов идемпотентен.
    /// </summary>
    public static void Configure(JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(argument: options);

        options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
        options.RespectNullableAnnotations = true;

        EnsureConverter(options: options, converter: EnumConverter);
        EnsureConverter(options: options, converter: VersionConverter);
        ConfigureTypeInfoResolver(options: options);
    }

    private static void EnsureConverter<TConverter>(
        JsonSerializerOptions options,
        TConverter converter
    ) where TConverter : JsonConverter
    {
        foreach (TConverter existing in options.Converters.OfType<TConverter>().ToArray())
            options.Converters.Remove(item: existing);

        options.Converters.Add(item: converter);
    }

    private static void ConfigureTypeInfoResolver(JsonSerializerOptions options)
    {
        IList<IJsonTypeInfoResolver> chain = options.TypeInfoResolverChain;
        if (chain.Contains(item: SduiTypeInfoResolver.Instance))
            return;

        if (chain.Count == 0)
            chain.Add(item: new DefaultJsonTypeInfoResolver());

        chain.Insert(index: 0, item: SduiTypeInfoResolver.Instance);
    }
}
