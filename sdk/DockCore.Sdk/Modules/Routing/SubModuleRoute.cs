using System.Collections.Immutable;

namespace DockCore.Sdk.Modules.Routing;

/// <summary>
/// Маршрут вложенного экрана модуля с сегментами пути
/// (например, <c>logs/worker-jobs</c>).
/// </summary>
public sealed class SubModuleRoute : ModuleRoute
{
    internal SubModuleRoute(
        ImmutableArray<string> segments,
        IReadOnlyDictionary<string, string> query
    ) : base(query: query)
        => Segments = segments;

    /// <summary>Упорядоченные непустые сегменты вложенного пути.</summary>
    public ImmutableArray<string> Segments { get; }

    /// <summary>Относительный путь вложенного экрана, объединённый через <c>/</c>.</summary>
    public string SubPath => String.Join(separator: '/', values: Segments);

    /// <inheritdoc />
    public override bool Equals(ModuleRoute? other)
    {
        if (!base.Equals(other: other))
            return false;

        SubModuleRoute otherSub = (SubModuleRoute)other!;
        return Segments.AsSpan().SequenceEqual(
            other: otherSub.Segments.AsSpan(),
            comparer: StringComparer.Ordinal
        );
    }

    /// <inheritdoc />
    public override int GetHashCode()
    {
        HashCode hash = new HashCode();
        hash.Add(value: base.GetHashCode());

        foreach (string segment in Segments)
            hash.Add(value: segment, comparer: StringComparer.Ordinal);

        return hash.ToHashCode();
    }
}
