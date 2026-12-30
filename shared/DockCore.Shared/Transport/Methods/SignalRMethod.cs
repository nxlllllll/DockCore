namespace DockCore.Shared.Transport.Methods;

/// <summary>Базовое описание протокольного метода SignalR.</summary>
public abstract class SignalRMethod
{
    /// <summary>Протокольное имя метода SignalR.</summary>
    public abstract string Name { get; }

    /// <summary>Тип аргумента запроса.</summary>
    public abstract Type RequestType { get; }

    /// <summary>Тип возвращаемого ответа.</summary>
    public abstract Type ResponseType { get; }

    /// <summary>
    /// Необязательное ограничение времени ожидания ответа для этого метода;
    /// при значении <see langword="null" /> используется таймаут клиента по умолчанию.
    /// </summary>
    public virtual TimeSpan? Timeout => null;

    /// <inheritdoc />
    public override string ToString()
        => Name;
}
