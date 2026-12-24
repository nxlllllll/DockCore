using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Runtime.InteropServices;
using DockCore.Sdk.Serialization;

namespace DockCore.Sdk.Modules.Routing;

/// <summary>
/// Базовый маршрут экрана внутри модуля DockCore: главный экран
/// (<see cref="MainModuleRoute"/>) или вложенный (<see cref="SubModuleRoute"/>).
/// </summary>
[JsonMappedBy<ModuleRouteContract>]
public abstract class ModuleRoute : IEquatable<ModuleRoute>
{
    private static readonly FrozenDictionary<string, string> EmptyQuery = [];

    private protected ModuleRoute(IReadOnlyDictionary<string, string> query) => Query = query;

    /// <summary>Экземпляр маршрута главного экрана модуля без query-параметров.</summary>
    public static MainModuleRoute Main { get; } = new MainModuleRoute(query: EmptyQuery);

    /// <summary>Параметры запроса (query string), переданные при открытии экрана.</summary>
    public IReadOnlyDictionary<string, string> Query { get; }

    /// <summary>
    /// Разбирает относительный путь внутри модуля и параметры запроса
    /// в <see cref="MainModuleRoute"/> или <see cref="SubModuleRoute"/>.
    /// </summary>
    public static ModuleRoute Parse(
        string? subPath,
        IReadOnlyDictionary<string, string>? query = null)
    {
        FrozenDictionary<string, string> normalizedQuery = NormalizeQuery(query: query);
        ImmutableArray<string> segments = ExtractSegments(subPath: subPath);

        if (!segments.IsEmpty)
            return new SubModuleRoute(segments: segments, query: normalizedQuery);

        if (normalizedQuery.Count == 0)
            return Main;

        return new MainModuleRoute(query: normalizedQuery);
    }

    /// <inheritdoc />
    public virtual bool Equals(ModuleRoute? other)
    {
        if (ReferenceEquals(objA: this, objB: other))
            return true;

        if (other is null || GetType() != other.GetType())
            return false;

        return QueryEquals(left: Query, right: other.Query);
    }

    /// <inheritdoc />
    public sealed override bool Equals(object? obj)
        => Equals(other: obj as ModuleRoute);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(
        value1: GetType(),
        value2: ComputeQueryHashCode(query: Query)
    );

    private static ImmutableArray<string> ExtractSegments(string? subPath)
    {
        if (String.IsNullOrEmpty(value: subPath))
            return [];

        if (subPath.Contains(value: '\\') || subPath.Any(predicate: Char.IsControl))
            throw new ArgumentException(message: "Route contains forbidden characters.", paramName: nameof(subPath));

        string[] segments = subPath.Split(
            separator: '/',
            options: StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
        );

        if (segments.ContainsAny(value0: ".", value1: ".."))
            throw new ArgumentException(message: "Route is not allowed.", paramName: nameof(subPath));

        return ImmutableCollectionsMarshal.AsImmutableArray(array: segments);
    }

    private static FrozenDictionary<string, string> NormalizeQuery(IReadOnlyDictionary<string, string>? query)
    {
        if (query is null || query.Count == 0)
            return EmptyQuery;

        FrozenDictionary<string, string> normalized = query.ToFrozenDictionary(comparer: StringComparer.Ordinal);
        if (normalized.Values.Contains(value: null, comparer: StringComparer.Ordinal))
            throw new ArgumentException(message: "Route parameter values cannot be null.", paramName: nameof(query));

        return normalized;
    }

    private static bool QueryEquals(
        IReadOnlyDictionary<string, string> left,
        IReadOnlyDictionary<string, string> right)
    {
        if (left.Count != right.Count)
            return false;

        foreach (KeyValuePair<string, string> pair in left)
        {
            bool hasKey = right.TryGetValue(key: pair.Key, value: out string? otherValue);
            bool valuesEqual = String.Equals(a: pair.Value, b: otherValue, comparisonType: StringComparison.Ordinal);

            if (!hasKey || !valuesEqual)
                return false;
        }

        return true;
    }

    private static int ComputeQueryHashCode(IReadOnlyDictionary<string, string> query)
    {
        int hash = 0;
        foreach (KeyValuePair<string, string> pair in query)
        {
            hash ^= HashCode.Combine(
                value1: StringComparer.Ordinal.GetHashCode(obj: pair.Key),
                value2: StringComparer.Ordinal.GetHashCode(obj: pair.Value)
            );
        }

        return hash;
    }
}
