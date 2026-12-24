using System.Runtime.CompilerServices;

namespace DockCore.Sdk.Creation;

/// <summary>Проверяет типы параметров создания модели.</summary>
public abstract class CreationParameters<TModel> : ICreationParameters<TModel>
{
    /// <inheritdoc />
    public abstract TValue Get<TValue>(string name);

    /// <summary>Возвращает значение только при точном совпадении типов.</summary>
    protected static TRequested GetValue<TDeclared, TRequested>(string name, TDeclared value)
    {
        // Для Unsafe.As необходимы идентичные типы, одной совместимости по наследованию недостаточно.
        if (typeof(TDeclared) != typeof(TRequested))
        {
            throw new InvalidOperationException(message:
                $"Parameter '{name}' of '{typeof(TModel)}' has type '{typeof(TDeclared)}', " +
                $"but '{typeof(TRequested)}' was requested."
            );
        }

        return Unsafe.As<TDeclared, TRequested>(source: ref value);
    }

    /// <summary>Создаёт исключение для неизвестного параметра.</summary>
    protected static KeyNotFoundException CreateUnknownParameterException(string name)
        => new KeyNotFoundException(message: $"Unknown parameter '{name}' for '{typeof(TModel)}'.");
}
