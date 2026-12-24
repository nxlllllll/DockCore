using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using DockCore.Generated;
using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Sdui.Serialization;

namespace DockCore.Sdk.Serialization;

/// <summary>Настраивает сериализацию JSON для контрактов DockCore.</summary>
public static class DockCoreJsonConfigurator
{
    private static readonly EnumJsonConverterFactory EnumConverter = new EnumJsonConverterFactory();

    private static readonly SduiContractVersionJsonConverter VersionConverter = new SduiContractVersionJsonConverter();

    private static readonly StringIdentifierJsonConverter<NodeId> NodeIdConverter =
        new StringIdentifierJsonConverter<NodeId>(create: static value => new NodeId(Value: value));

    private static readonly StringIdentifierJsonConverter<ModuleId> ModuleIdConverter =
        new StringIdentifierJsonConverter<ModuleId>(create: static value => new ModuleId(Value: value));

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

        JsonContractRegistry.Register(options: options);
        options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
        options.RespectNullableAnnotations = true;

        RemoveConverters<JsonStringEnumConverter>(options: options);
        EnsureConverter(options: options, converter: EnumConverter);
        EnsureConverter(options: options, converter: VersionConverter);
        EnsureConverter(options: options, converter: NodeIdConverter);
        EnsureConverter(options: options, converter: ModuleIdConverter);
        ConfigureTypeInfoResolver(options: options);
    }

    /// <summary>Добавляет контракты сборки после проверки всех открытых дискриминаторов.</summary>
    public static void RegisterContracts(
        JsonSerializerOptions options,
        IReadOnlyList<JsonConverter> converters)
    {
        ArgumentNullException.ThrowIfNull(argument: options);
        ArgumentNullException.ThrowIfNull(argument: converters);

        IList<JsonConverter> current = options.Converters;
        List<JsonConverter> proposed = MergeConverters(current: current, incoming: converters);

        // Сначала проверяем всю сборку. При конфликте активные конвертеры остаются прежними.
        for (int i = 0; i < proposed.Count; i++)
        {
            if (proposed[i] is IJsonExtensionHost host)
                proposed[i] = host.BindExtensions(converters: proposed);
        }

        for (int i = 0; i < proposed.Count; i++)
        {
            if (i >= current.Count)
                current.Add(item: proposed[i]);
            else if (!ReferenceEquals(objA: current[i], objB: proposed[i]))
                current[i] = proposed[i];
        }
    }

    private static List<JsonConverter> MergeConverters(
        IList<JsonConverter> current,
        IReadOnlyList<JsonConverter> incoming)
    {
        List<JsonConverter> proposed = current.ToList();
        List<JsonConverter>? pendingVariants = null;
        Dictionary<Type, JsonConverter> known = new Dictionary<Type, JsonConverter>();
        foreach (JsonConverter existing in current)
        {
            if (existing.Type is { } type)
                known.TryAdd(key: type, value: existing);
        }

        foreach (JsonConverter converter in incoming)
        {
            Type target = converter.Type ?? throw new InvalidOperationException(message:
                "A generated JSON contract must declare its target type.");
            if (known.TryAdd(key: target, value: converter))
            {
                proposed.Add(item: converter);
                continue;
            }

            JsonConverter existing = known[target];
            if (converter is not IJsonVariantRegistration || existing.GetType() == converter.GetType())
                continue;

            if (existing is IJsonVariantRegistration)
                throw new InvalidOperationException(message:
                    $"Conflicting JSON variants for '{target}' from " +
                    $"'{existing.GetType().AssemblyQualifiedName}' and '{converter.GetType().AssemblyQualifiedName}'.");

            // Родитель может идти после обоих вариантов в той же регистрации.
            if (existing is IJsonContractConverter)
            {
                pendingVariants ??= [];
                pendingVariants.Add(item: converter);
            }
        }

        if (pendingVariants is null)
            return proposed;

        foreach (IJsonExtensionHost host in proposed.OfType<IJsonExtensionHost>())
        {
            foreach (JsonConverter variant in pendingVariants)
                host.ValidateExtension(converter: variant);
        }

        return proposed;
    }

    private static void EnsureConverter<TConverter>(
        JsonSerializerOptions options,
        TConverter converter
    ) where TConverter : JsonConverter
    {
        RemoveConverters<TConverter>(options: options);
        options.Converters.Add(item: converter);
    }

    private static void RemoveConverters<TConverter>(JsonSerializerOptions options) where TConverter : JsonConverter
    {
        foreach (TConverter existing in options.Converters.OfType<TConverter>().ToArray())
            options.Converters.Remove(item: existing);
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
