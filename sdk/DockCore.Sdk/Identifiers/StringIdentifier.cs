using System.Diagnostics.CodeAnalysis;

namespace DockCore.Sdk.Identifiers;

/// <summary>Строковый идентификатор с учётом регистра и типа.</summary>
public abstract record StringIdentifier<TSelf> : Identifier<TSelf, string>
    where TSelf : StringIdentifier<TSelf>, IIdentifier<TSelf, string>
{
    /// <summary>Отклоняет пустые и пробельные строки.</summary>
    protected StringIdentifier(string value) : base(value: value)
        => ArgumentException.ThrowIfNullOrWhiteSpace(argument: value);

    /// <summary>Проверяет строку и возвращает идентификатор при успехе.</summary>
    [SuppressMessage(category: "Design", checkId: "CA1000", Justification = "Called on the concrete ID type.")]
    public static bool TryParse(
        string? value,
        [NotNullWhen(returnValue: true)] out TSelf? result)
    {
        result = null;
        if (String.IsNullOrWhiteSpace(value: value))
            return false;

        result = TSelf.Create(value: value);
        return true;
    }
}
