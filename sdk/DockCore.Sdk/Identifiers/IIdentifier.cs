using System.Diagnostics.CodeAnalysis;

namespace DockCore.Sdk.Identifiers;

/// <summary>Определяет фабрику и правила разбора типизированного идентификатора.</summary>
public interface IIdentifier<TSelf, TValue>
    where TSelf : class
{
    /// <summary>Создаёт идентификатор из значения.</summary>
    static abstract TSelf Create(TValue value);

    /// <summary>Проверяет строку и возвращает идентификатор при успехе.</summary>
    static abstract bool TryParse(
        string? value,
        [NotNullWhen(returnValue: true)] out TSelf? result
    );
}
