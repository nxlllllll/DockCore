namespace DockCore.Shared;

/// <summary>Вспомогательные расширения для сравнимых значений.</summary>
public static class ComparableExtensions
{
    /// <summary>Проверяет, попадает ли значение в замкнутый диапазон [<paramref name="min" />, <paramref name="max" />].</summary>
    public static bool IsBetween<T>(
        this T value,
        T min,
        T max
    ) where T : IComparable<T>
        => value.CompareTo(other: min) >= 0 && value.CompareTo(other: max) <= 0;
}
