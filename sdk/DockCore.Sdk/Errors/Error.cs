using DockCore.Sdk.Results;

namespace DockCore.Sdk.Errors;

/// <summary>Ошибка со стабильным кодом и публичным описанием.</summary>
public abstract record Error : IFaultedResult
{
    /// <summary>Определяет код по атрибуту конкретного типа ошибки.</summary>
    protected Error()
    {
        Code = ErrorCodeAttribute.GetCode(type: GetType());
        Message = Code;
    }

    /// <summary>Сохраняет код и публичное сообщение, включая пустую строку.</summary>
    protected Error(string code, string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(argument: code);
        ArgumentNullException.ThrowIfNull(argument: message);
        Code = code;
        Message = message;
    }

    /// <summary>Стабильный код ошибки.</summary>
    public string Code { get; }

    /// <summary>Публичное описание ошибки без локальной диагностики.</summary>
    public virtual string Message { get; }
}
