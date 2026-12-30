namespace DockCore.Sdk.Results;

/// <summary>Отказ с публичным описанием.</summary>
public interface IFaultedResult : IResultCase
{
    /// <summary>Стабильный код ошибки.</summary>
    string Code { get; }

    /// <summary>Сообщение для пользователя.</summary>
    string Message { get; }
}
