using System.Collections;
using System.Collections.Frozen;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using DockCore.Sdk.Creation;

namespace DockCore.Sdk.Serialization;

/// <summary>Общая граница JSON-объекта для конвертеров, созданных по Fluent-контракту.</summary>
/// <remarks>
/// Сам объект обязателен, в том числе в коллекции. Поле Optional принимает null
/// и учитывает <see cref="JsonSerializerOptions.DefaultIgnoreCondition"/> при записи.
/// </remarks>
public abstract class JsonContractConverter<T> : JsonConverter<T>, IJsonContractConverter
{
    private FrozenDictionary<string, IJsonContractVariant<T>>? _extensions;
    private readonly ConditionalWeakTable<JsonSerializerOptions, object> _validated = new();

    /// <summary>Передаёт null конвертеру для проверки обязательности объекта.</summary>
    public sealed override bool HandleNull => true;

    /// <summary>Вызывает фабрику модели, включая явную реализацию интерфейса.</summary>
    protected static TModel CreateSelf<TModel>(ICreationParameters<TModel> parameters)
        where TModel : ISelfCreator<TModel>
        => TModel.Create(parameters: parameters);

    /// <inheritdoc />
    public sealed override T Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
            throw CreateExpectedObjectException();

        ValidateNames(options: options);
        return ReadStandalone(reader: ref reader, options: options);
    }

    /// <inheritdoc />
    public sealed override void Write(
        Utf8JsonWriter writer,
        T value,
        JsonSerializerOptions options)
    {
        if (value is null)
            throw CreateExpectedObjectException();

        ValidateNames(options: options);
        writer.WriteStartObject();
        WriteStandalone(writer: writer, value: value, options: options);
        writer.WriteEndObject();
    }

    private void ValidateNames(JsonSerializerOptions options)
    {
        if (!options.IsReadOnly)
        {
            CheckNames(options: options);
            return;
        }

        if (!_validated.TryGetValue(key: options, value: out _))
            _validated.GetValue(key: options, createValueCallback: CheckNames);
    }

    private object CheckNames(JsonSerializerOptions options)
    {
        JsonContractNames names = new JsonContractNames(options: options, contract: GetType());
        DescribeStandaloneFields(names: names);
        return new object();
    }

    /// <summary>Описывает имена полей при самостоятельной сериализации.</summary>
    protected virtual void DescribeStandaloneFields(JsonContractNames names)
        => DescribeObjectFields(names: names);

    /// <summary>Описывает поля объекта при разворачивании в родительский контракт.</summary>
    protected virtual void DescribeObjectFields(JsonContractNames names) { }

    /// <summary>Описывает поля выбранного варианта без общих полей родителя.</summary>
    protected virtual void DescribeVariantFields(JsonContractNames names)
        => DescribeObjectFields(names: names);

    void IJsonContractConverter.DescribeVariantFields(JsonContractNames names)
        => DescribeVariantFields(names: names);

    /// <summary>Описывает общие поля открытого контракта для внешнего варианта.</summary>
    protected virtual void DescribeParentFields(JsonContractNames names) { }

    /// <summary>Включает поля контракта из другой сборки.</summary>
    protected static void DescribeNested<TValue>(JsonContractNames names)
    {
        if (names.Options.GetTypeInfo<TValue>().Converter is JsonContractConverter<TValue> converter)
            converter.DescribeObjectFields(names: names);
    }

    /// <summary>Включает собственные поля варианта из другой сборки.</summary>
    protected static void DescribeNestedVariant<TValue>(JsonContractNames names)
    {
        if (names.Options.GetTypeInfo<TValue>().Converter is JsonContractConverter<TValue> converter)
            converter.DescribeVariantFields(names: names);
    }

    /// <summary>Включает общие поля родителя из другой сборки.</summary>
    protected static void DescribeParent<TParent>(JsonContractNames names)
    {
        if (names.Options.GetTypeInfo<TParent>().Converter is JsonContractConverter<TParent> converter)
            converter.DescribeParentFields(names: names);
    }

    /// <summary>Проверяет только подключённые к текущим настройкам расширения.</summary>
    protected static void DescribeExtensions(JsonContractNames names)
    {
        if (names.Options.GetTypeInfo<T>().Converter is not JsonContractConverter<T> { _extensions: { } index })
            return;

        names.IncludeVariants(variants: index.Values
            .Where(predicate: variant => variant.IsActive(options: names.Options))
            .OfType<IJsonContractConverter>()
            .Select<IJsonContractConverter, Action<JsonContractNames>>(
                selector: static variant => variant.DescribeVariantFields
            )
            .ToArray());
    }

    /// <summary>Читает объект со своими границами JSON и вложенными свойствами.</summary>
    protected virtual T ReadStandalone(
        ref Utf8JsonReader reader,
        JsonSerializerOptions options
    ) => ReadObject(reader: ref reader, options: options);

    /// <summary>Записывает содержимое объекта, когда он не разворачивается в родителе.</summary>
    protected virtual void WriteStandalone(
        Utf8JsonWriter writer,
        T value,
        JsonSerializerOptions options
    ) => WriteFields(writer: writer, value: value, options: options);

    /// <summary>Читает объект от открывающей до закрывающей скобки включительно.</summary>
    protected abstract T ReadObject(
        ref Utf8JsonReader reader,
        JsonSerializerOptions options
    );

    /// <summary>Записывает только объявленные поля без границ объекта.</summary>
    protected abstract void WriteFields(
        Utf8JsonWriter writer,
        T value,
        JsonSerializerOptions options
    );

    /// <summary>Читает вариант после того, как родитель уже проверил дискриминатор.</summary>
    protected virtual T ReadSelectedVariant(
        ref Utf8JsonReader reader,
        JsonSerializerOptions options
    ) => ReadObject(reader: ref reader, options: options);

    /// <summary>Записывает вариант без общих полей, уже записанных родителем.</summary>
    protected virtual void WriteSelectedVariant(
        Utf8JsonWriter writer,
        T value,
        JsonSerializerOptions options
    ) => WriteFields(writer: writer, value: value, options: options);

    /// <summary>Получает открытый контракт из настроек текущей операции.</summary>
    protected static IJsonContractParent<TParent> ResolveParent<TParent>(JsonSerializerOptions options)
        => options.GetTypeInfo<TParent>().Converter as IJsonContractParent<TParent> ?? throw new JsonException(
            message: $"Register an open JSON contract for '{typeof(TParent)}'."
        );

    /// <summary>Проверяет внешний вариант и пропускает конвертеры других контрактов.</summary>
    protected static IJsonContractVariant<T>? ValidateExtension(
        JsonConverter converter,
        Func<string, Type, bool> isLocal)
    {
        if (converter is not IJsonContractVariant<T> variant)
            return null;

        string key = variant.Discriminator;
        if (isLocal(arg1: key, arg2: converter.Type!))
            throw new InvalidOperationException(message:
                $"Variant '{converter.Type}' conflicts with a local mapping of '{typeof(T)}' for '{key}'.");

        return variant;
    }

    /// <summary>Создаёт отдельный конвертер при изменении набора внешних вариантов.</summary>
    protected JsonConverter BindExtensions(
        IReadOnlyList<JsonConverter> converters,
        StringComparer comparer,
        Func<string, Type, bool> isLocal,
        Func<JsonContractConverter<T>> create)
    {
        Dictionary<string, IJsonContractVariant<T>>? variants = null;
        foreach (JsonConverter converter in converters)
        {
            if (ValidateExtension(converter: converter, isLocal: isLocal) is not { } variant)
                continue;

            string key = variant.Discriminator;
            variants ??= new Dictionary<string, IJsonContractVariant<T>>(comparer: comparer);
            if (!variants.TryAdd(key: key, value: variant))
            {
                JsonConverter first = (JsonConverter)variants[key];
                throw new InvalidOperationException(message:
                    $"Duplicate discriminator '{key}' for '{typeof(T)}' on '{first.Type}' and '{converter.Type}'.");
            }
        }

        if (variants is null)
        {
            if (_extensions is null)
                return this;

            return create();
        }

        if (_extensions is not null && _extensions.Count == variants.Count &&
            variants.All(predicate: pair => _extensions.TryGetValue(key: pair.Key, value: out var current) &&
                ReferenceEquals(objA: current, objB: pair.Value)))
            return this;

        JsonContractConverter<T> bound = create();
        bound._extensions = variants.ToFrozenDictionary(comparer: comparer);
        return bound;
    }

    /// <summary>Ищет внешний вариант в индексе открытого контракта текущих настроек.</summary>
    protected static IJsonContractVariant<T>? FindExtension(JsonSerializerOptions options, string key)
    {
        if (options.GetTypeInfo<T>().Converter is JsonContractConverter<T> { _extensions: { } index } &&
            index.TryGetValue(key: key, value: out IJsonContractVariant<T>? variant) &&
            variant.IsActive(options: options))
            return variant;

        return null;
    }

    /// <summary>Читает выбранный по дискриминатору вариант из другой сборки.</summary>
    protected static TValue ReadNestedVariant<TValue>(
        ref Utf8JsonReader reader,
        JsonSerializerOptions options
    ) => ResolveNestedConverter<TValue>(options: options).ReadSelectedVariant(
        reader: ref reader,
        options: options
    );

    /// <summary>Записывает собственные поля выбранного варианта из другой сборки.</summary>
    protected static void WriteNestedVariant<TValue>(
        Utf8JsonWriter writer,
        TValue value,
        JsonSerializerOptions options
    ) => ResolveNestedConverter<TValue>(options: options).WriteSelectedVariant(
        writer: writer,
        value: value,
        options: options
    );

    /// <summary>Читает вложенный контракт из того же объекта.</summary>
    protected static TValue ReadNested<TValue>(
        ref Utf8JsonReader reader,
        JsonSerializerOptions options
    ) => ResolveNestedConverter<TValue>(options: options).ReadObject(
        reader: ref reader,
        options: options
    );

    /// <summary>Включает объявленные поля вложенного контракта в текущий объект.</summary>
    protected static void WriteNested<TValue>(
        Utf8JsonWriter writer,
        TValue value,
        JsonSerializerOptions options
    ) => ResolveNestedConverter<TValue>(options: options).WriteFields(
        writer: writer,
        value: value,
        options: options
    );

    /// <summary>Проверяет значение перед записью полей плоского объекта.</summary>
    protected static TValue RequireNestedValue<TValue>(TValue value)
        => value ?? throw new JsonException(message: $"Expected a non-null '{typeof(TValue)}'.");

    /// <summary>Применяет политику имён к свойству модели без явного имени в контракте.</summary>
    protected static string GetPropertyName(
        JsonSerializerOptions options,
        string property
    ) => JsonContractNames.Resolve(options: options, property: property);

    /// <summary>Сравнивает имя текущего свойства с учётом настроек чтения.</summary>
    protected static bool MatchesPropertyName(
        ref Utf8JsonReader reader,
        string name,
        JsonSerializerOptions options)
    {
        if (!options.PropertyNameCaseInsensitive)
            return reader.ValueTextEquals(text: name);

        return String.Equals(
            a: reader.GetString(),
            b: name,
            comparisonType: StringComparison.OrdinalIgnoreCase
        );
    }

    /// <summary>Читает значение обязательного поля.</summary>
    protected static TValue ReadRequired<TValue>(
        ref Utf8JsonReader reader,
        string name,
        JsonSerializerOptions options)
    {
        if (!reader.Read() || reader.TokenType == JsonTokenType.Null)
            throw CreateMissingValueException(name: name);

        return JsonSerializer.Deserialize(
            reader: ref reader,
            jsonTypeInfo: options.GetTypeInfo<TValue>()
        ) ?? throw CreateMissingValueException(name: name);
    }

    /// <summary>Принимает явный null до вызова конвертера вложенного объекта.</summary>
    protected static TValue? ReadOptional<TValue>(
        ref Utf8JsonReader reader,
        JsonSerializerOptions options)
    {
        if (!reader.Read())
            throw new JsonException(message: "Expected a JSON property value.");

        if (reader.TokenType == JsonTokenType.Null)
            return default;

        return JsonSerializer.Deserialize(reader: ref reader, jsonTypeInfo: options.GetTypeInfo<TValue>());
    }

    /// <summary>Сообщает об отсутствии обязательного значения.</summary>
    protected static JsonException CreateMissingValueException(string name)
        => new JsonException(message: $"Missing required JSON value '{name}'.");

    /// <summary>Ищет дискриминатор копией читателя, сохраняя исходную позицию для варианта.</summary>
    protected static string ReadDiscriminator(
        Utf8JsonReader reader,
        string name,
        JsonSerializerOptions options,
        out long position)
    {
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            if (MatchesPropertyName(reader: ref reader, name: name, options: options))
            {
                if (!reader.Read() || reader.TokenType != JsonTokenType.String ||
                    reader.GetString() is not { } value || String.IsNullOrWhiteSpace(value: value))
                    throw new JsonException(message: $"Expected a non-blank string for '{name}'.");

                position = reader.TokenStartIndex;
                return value;
            }

            reader.Skip();
        }

        throw CreateMissingValueException(name: name);
    }

    /// <summary>Проверяет дискриминатор при прямом обращении к конкретному варианту.</summary>
    protected static void EnsureDiscriminatorMatches(
        string value,
        string expected,
        StringComparison comparison)
    {
        if (!value.Equals(value: expected, comparisonType: comparison))
            throw new JsonException(message: $"Expected discriminator '{expected}', got '{value}'.");
    }

    /// <summary>Записывает поле без создания промежуточного JSON-дерева.</summary>
    protected static void WriteValue<TValue>(
        Utf8JsonWriter writer,
        string name,
        TValue value,
        JsonSerializerOptions options)
    {
        if (value is null)
            throw CreateMissingValueException(name: name);

        writer.WritePropertyName(propertyName: name);
        JsonSerializer.Serialize(
            writer: writer,
            value: value,
            jsonTypeInfo: options.GetTypeInfo<TValue>()
        );
    }

    /// <summary>Записывает необязательное поле с учётом политики пропуска значений.</summary>
    protected static void WriteOptional<TValue>(
        Utf8JsonWriter writer,
        string name,
        TValue? value,
        JsonSerializerOptions options)
    {
        if (value is null)
        {
            if (options.DefaultIgnoreCondition == JsonIgnoreCondition.Never)
                writer.WriteNull(propertyName: name);

            return;
        }

        if (options.DefaultIgnoreCondition == JsonIgnoreCondition.WhenWritingDefault &&
            EqualityComparer<TValue>.Default.Equals(x: value, y: default))
            return;

        WriteValue<TValue>(writer: writer, name: name, value: value, options: options);
    }

    /// <summary>Пропускает пустую коллекцию. Ленивую последовательность перечисляет ровно один раз.</summary>
    protected static void WriteCollection<TValue, TItem>(
        Utf8JsonWriter writer,
        string name,
        TValue? value,
        JsonSerializerOptions options
    ) where TValue : IEnumerable
    {
        if (value is null)
        {
            WriteOptional<TValue>(writer: writer, name: name, value: value, options: options);
            return;
        }

        int? count = value switch
        {
            string text => text.Length,
            ICollection collection => collection.Count,
            IReadOnlyCollection<TItem> collection => collection.Count,
            ICollection<TItem> collection => collection.Count,
            _ => null,
        };
        if (count.HasValue)
        {
            if (count.Value > 0)
                WriteValue(writer: writer, name: name, value: value, options: options);

            return;
        }

        bool started = false;
        foreach (TItem item in value)
        {
            if (!started)
            {
                writer.WriteStartArray(propertyName: name);
                started = true;
            }

            JsonSerializer.Serialize(writer: writer, value: item, jsonTypeInfo: options.GetTypeInfo<TItem>());
        }

        if (started)
            writer.WriteEndArray();
    }

    private static JsonException CreateExpectedObjectException()
        => new JsonException(message: $"Expected a JSON object for '{typeof(T)}'.");

    private static JsonContractConverter<TValue> ResolveNestedConverter<TValue>(JsonSerializerOptions options)
        => options.GetTypeInfo<TValue>().Converter as JsonContractConverter<TValue> ?? throw new JsonException(
            message: $"Register a JSON contract converter for '{typeof(TValue)}'."
        );
}
