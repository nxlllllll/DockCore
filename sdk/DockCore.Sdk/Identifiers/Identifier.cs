using System.Diagnostics.CodeAnalysis;

namespace DockCore.Sdk.Identifiers;

/// <summary>Хранит неизменяемое значение и реализует общий разбор идентификаторов.</summary>
public abstract record Identifier<TSelf, TValue> : IParsable<TSelf>
    where TSelf : Identifier<TSelf, TValue>, IIdentifier<TSelf, TValue>
    where TValue : notnull
{
    /// <summary>Сохраняет значение идентификатора.</summary>
    protected Identifier(TValue value)
        => Value = value;

    /// <summary>Исходное значение идентификатора.</summary>
    public TValue Value { get; }

    /// <inheritdoc />
    public sealed override string ToString()
        => Value.ToString()!;

    /// <summary>Разбирает строку или выбрасывает FormatException.</summary>
    [SuppressMessage(category: "Design", checkId: "CA1000", Justification = "Called on the concrete ID type.")]
    public static TSelf Parse(string value)
    {
        if (!TSelf.TryParse(value: value, result: out TSelf? result))
            throw new FormatException(message: $"Invalid {typeof(TSelf).Name}.");

        return result;
    }

    static TSelf IParsable<TSelf>.Parse(
        string s,
        IFormatProvider? provider
    ) => Parse(value: s);

    static bool IParsable<TSelf>.TryParse(
        [NotNullWhen(returnValue: true)] string? s,
        IFormatProvider? provider,
        [MaybeNullWhen(returnValue: false)] out TSelf result
    ) => TSelf.TryParse(value: s, result: out result);
}
