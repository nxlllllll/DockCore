using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using DockCore.Sdk.Sdui.Actions;
using DockCore.Sdk.Sdui.Attributes;
using DockCore.Sdk.Sdui.Nodes;

namespace DockCore.Sdk.Sdui.Serialization;

/// <summary>
/// Настраивает <see cref="JsonSerializerOptions"/> для SDUI-контрактов DockCore:
/// автоматически регистрирует подтипы <see cref="UiNode"/> и <see cref="SduiAction"/>
/// с fail-fast валидацией при старте.
/// </summary>
public static class SduiJsonConfigurator
{
    /// <summary>Имя JSON-свойства дискриминатора полиморфных типов SDUI.</summary>
    public const string DiscriminatorPropertyName = "type";

    private static readonly JsonStringEnumConverter EnumConverter = new JsonStringEnumConverter(
        namingPolicy: JsonNamingPolicy.CamelCase,
        allowIntegerValues: false
    );

    private static readonly SduiContractVersionJsonConverter VersionConverter = new SduiContractVersionJsonConverter();

    /// <summary>
    /// Создаёт новый экземпляр <see cref="JsonSerializerOptions"/>
    /// с полной конфигурацией SDUI.
    /// </summary>
    public static JsonSerializerOptions CreateOptions()
    {
        JsonSerializerOptions options = new JsonSerializerOptions();
        Configure(options: options);
        return options;
    }

    /// <summary>
    /// Применяет настройки SDUI-сериализации к существующему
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

    /// <summary>
    /// Находит и валидирует все конкретные подтипы <typeparamref name="TBase"/>
    /// в его сборке по атрибуту <typeparamref name="TAttribute"/>.
    /// </summary>
    public static IReadOnlyList<JsonDerivedType> ResolveDerivedTypes<TBase, TAttribute>()
        where TAttribute : SduiTypeAttribute
        => ResolveDerivedTypes<TBase, TAttribute>(candidateTypes: typeof(TBase).Assembly.GetTypes());

    /// <summary>
    /// Находит и валидирует конкретные подтипы <typeparamref name="TBase"/>
    /// из переданного набора типов с fail-fast проверкой атрибутов и дубликатов.
    /// </summary>
    public static IReadOnlyList<JsonDerivedType> ResolveDerivedTypes<TBase, TAttribute>(
        IEnumerable<Type> candidateTypes)
        where TAttribute : SduiTypeAttribute
    {
        ArgumentNullException.ThrowIfNull(argument: candidateTypes);
        EnsureNoJsonDerivedTypeAttribute<TBase, TAttribute>();

        List<SduiDerivedTypeDescriptor> descriptors = candidateTypes
            .Where(predicate: IsConcreteSubtype<TBase>)
            .Select(selector: ValidateSubtype<TAttribute>)
            .ToList();

        EnsureUniqueDiscriminators(descriptors: descriptors);

        return descriptors
            .OrderBy(keySelector: d => d.Discriminator, comparer: StringComparer.Ordinal)
            .Select(selector: d => new JsonDerivedType(derivedType: d.Subtype, typeDiscriminator: d.Discriminator))
            .ToArray();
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

    private static void EnsureNoJsonDerivedTypeAttribute<TBase, TAttribute>()
        where TAttribute : SduiTypeAttribute
    {
        Type baseType = typeof(TBase);
        if (!Attribute.IsDefined(element: baseType, attributeType: typeof(JsonDerivedTypeAttribute), inherit: false))
            return;

        throw new InvalidOperationException(message:
            $"Base type '{baseType.FullName}' must not declare [{nameof(JsonDerivedTypeAttribute)}]. " +
            $"Register concrete subtypes with [{typeof(TAttribute).Name}] instead."
        );
    }

    private static bool IsConcreteSubtype<TBase>(Type candidate)
        => candidate is { IsClass: true, IsAbstract: false, } && typeof(TBase).IsAssignableFrom(c: candidate);

    private static SduiDerivedTypeDescriptor ValidateSubtype<TAttribute>(Type candidate)
        where TAttribute : SduiTypeAttribute
    {
        if (!candidate.IsSealed)
        {
            throw new InvalidOperationException(
                message: $"Concrete SDUI subtype '{candidate.FullName}' must be sealed."
            );
        }

        TAttribute attribute = candidate.GetCustomAttribute<TAttribute>(inherit: false) ??
            throw new InvalidOperationException(
                message: $"Concrete SDUI subtype '{candidate.FullName}' must have [{typeof(TAttribute).Name}]."
            );

        return new SduiDerivedTypeDescriptor(Discriminator: attribute.TypeName, Subtype: candidate);
    }

    private static void EnsureUniqueDiscriminators(IEnumerable<SduiDerivedTypeDescriptor> descriptors)
    {
        Dictionary<string, Type> registry = new Dictionary<string, Type>(comparer: StringComparer.OrdinalIgnoreCase);

        foreach (SduiDerivedTypeDescriptor descriptor in descriptors)
        {
            if (registry.TryGetValue(key: descriptor.Discriminator, value: out Type? existingType))
            {
                throw new InvalidOperationException(message:
                    $"Duplicate SDUI discriminator '{descriptor.Discriminator}' declared by " +
                    $"'{existingType.FullName}' and '{descriptor.Subtype.FullName}'."
                );
            }

            registry.Add(key: descriptor.Discriminator, value: descriptor.Subtype);
        }
    }
}
