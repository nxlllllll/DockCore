using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DockCore.Sdk.Serialization;

/// <summary>Записывает комбинации флагов в порядке возрастания отдельных битов.</summary>
internal sealed class FlagsEnumJsonConverter<TEnum>(JsonConverter<TEnum> inner)
    : EnumJsonConverter<TEnum>(inner: inner) where TEnum : struct, Enum
{
    private static readonly KeyValuePair<TEnum, string>[] Flags = Enum.GetValues<TEnum>()
        .Distinct()
        .Where(predicate: static flag => flag.IsSingleFlag())
        .Select(selector: static flag => KeyValuePair.Create(key: flag, value: GetName(flag: flag)))
        .ToArray();

    protected override string? FormatCombination(TEnum value)
    {
        if (!value.IsMultiFlag())
            return null;

        List<string> names = [];
        foreach ((TEnum flag, string name) in Flags)
        {
            if (value.HasFlag(flag: flag))
                names.Add(item: name);
        }

        // Каждому установленному биту должно соответствовать одно уникальное значение.
        if (names.Count != value.CountSetBits())
            throw new JsonException(message: $"Unknown flags in {typeof(TEnum).Name}.");

        return String.Join(separator: ", ", values: names);
    }

    private static string GetName(TEnum flag)
    {
        string name = Enum.GetName(value: flag)!;
        return typeof(TEnum).GetField(name: name)?.GetCustomAttribute<JsonStringEnumMemberNameAttribute>()?.Name
            ?? JsonNamingPolicy.CamelCase.ConvertName(name: name);
    }
}
