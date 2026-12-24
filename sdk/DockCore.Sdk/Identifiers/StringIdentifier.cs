namespace DockCore.Sdk.Identifiers;

/// <summary>Строковый идентификатор с учётом регистра и типа.</summary>
public abstract record StringIdentifier
{
    /// <summary>Создаёт идентификатор из строки, содержащей хотя бы один непробельный символ.</summary>
    protected StringIdentifier(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(argument: value);
        Value = value;
    }

    /// <summary>Исходное значение идентификатора.</summary>
    public string Value { get; }

    /// <inheritdoc />
    public sealed override string ToString() => Value;
}
