using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace DockCore.Sdk.Serialization;

/// <summary>Проверяет итоговые имена полей одного JSON-объекта в сгенерированном контракте.</summary>
public sealed class JsonContractNames
{
    private static readonly ConditionalWeakTable<JsonSerializerOptions, ConcurrentDictionary<string, string>>
        Cache = new();

    private readonly Dictionary<string, string> _fields;
    private readonly HashSet<Action<JsonContractNames>> _path;
    private readonly Type _contract;

    internal JsonContractNames(JsonSerializerOptions options, Type contract)
    {
        Options = options;
        _contract = contract;
        _path = [];
        StringComparer comparer = StringComparer.Ordinal;
        if (options.PropertyNameCaseInsensitive)
            comparer = StringComparer.OrdinalIgnoreCase;

        _fields = new Dictionary<string, string>(comparer: comparer);
    }

    private JsonContractNames(JsonContractNames parent)
    {
        Options = parent.Options;
        _contract = parent._contract;
        _path = parent._path;
        _fields = new Dictionary<string, string>(comparer: parent._fields.Comparer);
    }

    /// <summary>Настройки, с которыми будет прочитан или записан объект.</summary>
    public JsonSerializerOptions Options { get; }

    internal static string Resolve(JsonSerializerOptions options, string property)
    {
        if (options.PropertyNamingPolicy is not { } policy)
            return property;

        if (!options.IsReadOnly)
            return policy.ConvertName(name: property) ?? property;

        return Cache.GetOrCreateValue(key: options).GetOrAdd(
            key: property,
            valueFactory: static (key, naming) => naming.ConvertName(name: key) ?? key,
            factoryArgument: policy
        );
    }

    /// <summary>Добавляет свойство модели с учётом уже занятых имён.</summary>
    public void Add<TModel>(string property, string name)
        => AddField(name: name, source: $"{typeof(TModel)}.{property}");

    /// <summary>Включает поля, которые записываются без собственной границы объекта.</summary>
    public void Include(Action<JsonContractNames> describe)
    {
        if (!_path.Add(item: describe))
            throw new InvalidOperationException(message: $"Recursive flattened JSON contract '{_contract}'.");

        describe(obj: this);
        _path.Remove(item: describe);
    }

    /// <summary>Разрешает повторение имени между взаимоисключающими вариантами.</summary>
    public void IncludeVariants(params Action<JsonContractNames>[] variants)
    {
        // Каждая ветка независима. С соседними полями может пересечься любая из них.
        Dictionary<string, string> union = new Dictionary<string, string>(comparer: _fields.Comparer);
        foreach (Action<JsonContractNames> describe in variants)
        {
            JsonContractNames branch = new JsonContractNames(parent: this);
            branch.Include(describe: describe);
            foreach (KeyValuePair<string, string> field in branch._fields)
                union.TryAdd(key: field.Key, value: field.Value);
        }

        foreach (KeyValuePair<string, string> field in union)
            AddField(name: field.Key, source: field.Value);
    }

    private void AddField(string name, string source)
    {
        if (!_fields.TryAdd(key: name, value: source))
            throw new InvalidOperationException(message:
                $"JSON name '{name}' conflicts between '{_fields[name]}' and '{source}' in contract '{_contract}'.");
    }
}
