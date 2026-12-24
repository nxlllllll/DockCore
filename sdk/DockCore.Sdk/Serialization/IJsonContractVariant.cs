using System.Text.Json;

namespace DockCore.Sdk.Serialization;

/// <summary>Связывает конвертер внешнего варианта с открытым контрактом.</summary>
public interface IJsonContractVariant<T> : IJsonVariantRegistration
{
    /// <summary>Значение дискриминатора, объявленное в расширении.</summary>
    string Discriminator { get; }

    /// <summary>Читает выбранный вариант от начала объекта.</summary>
    T ReadVariant(ref Utf8JsonReader reader, JsonSerializerOptions options);

    /// <summary>Записывает только собственные поля выбранного варианта.</summary>
    void WriteVariant(Utf8JsonWriter writer, T value, JsonSerializerOptions options);
}
