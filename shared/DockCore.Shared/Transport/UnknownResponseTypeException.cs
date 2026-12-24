using System.Text.Json;

namespace DockCore.Shared.Transport;

/// <summary>Агент вернул ответ с неизвестным строковым значением поля type.</summary>
/// <remarks>Сохраняет тип ответа в исходном регистре.</remarks>
public sealed class UnknownResponseTypeException(string responseType)
    : JsonException(message: $"Unknown agent response type '{responseType}'.")
{
    /// <summary>Полученное значение поля type.</summary>
    public string ResponseType { get; } = responseType;
}
