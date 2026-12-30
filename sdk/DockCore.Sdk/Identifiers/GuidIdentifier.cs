using System.Diagnostics.CodeAnalysis;

namespace DockCore.Sdk.Identifiers;

/// <summary>Идентификатор на основе непустого GUID в формате D.</summary>
public abstract record GuidIdentifier<TSelf> : Identifier<TSelf, Guid>
    where TSelf : GuidIdentifier<TSelf>, IIdentifier<TSelf, Guid>
{
    /// <summary>Отклоняет пустой GUID.</summary>
    protected GuidIdentifier(Guid value) : base(value: value)
    {
        if (value == Guid.Empty)
            throw new ArgumentException(message: "Identifier cannot be empty.", paramName: nameof(value));
    }

    /// <summary>Проверяет строку и возвращает идентификатор при успехе.</summary>
    [SuppressMessage(category: "Design", checkId: "CA1000", Justification = "Called on the concrete ID type.")]
    public static bool TryParse(
        string? value,
        [NotNullWhen(returnValue: true)] out TSelf? result)
    {
        result = null;
        if (!Guid.TryParseExact(input: value, format: "D", result: out Guid id) || id == Guid.Empty)
            return false;

        // TryParseExact допускает пробелы, знак «+» и префикс 0x в отдельных группах.
        if (!String.Equals(a: value, b: id.ToString(), comparisonType: StringComparison.OrdinalIgnoreCase))
            return false;

        result = TSelf.Create(value: id);
        return true;
    }
}
