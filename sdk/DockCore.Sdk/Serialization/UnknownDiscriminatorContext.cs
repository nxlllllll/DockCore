using System.Text.Json;

namespace DockCore.Sdk.Serialization;

/// <summary>Контекст неизвестного строкового значения JSON-дискриминатора.</summary>
public sealed class UnknownDiscriminatorContext
{
    /// <summary>Объявленный тип объекта, для которого выбирается вариант.</summary>
    public required Type TargetType { get; init; }

    /// <summary>Имя свойства-дискриминатора в JSON.</summary>
    public required string PropertyName { get; init; }

    /// <summary>Полученное значение без изменения регистра.</summary>
    public required string Value { get; init; }

    /// <summary>Настройки текущей десериализации.</summary>
    public required JsonSerializerOptions Options { get; init; }

    /// <summary>Смещение начала токена значения в байтах от начала входных данных.</summary>
    public required long BytePosition { get; init; }
}
