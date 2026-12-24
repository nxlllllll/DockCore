using System.Text.Json;

namespace DockCore.Sdk.Serialization;

/// <summary>Даёт внешнему варианту доступ к общим полям открытого контракта.</summary>
public interface IJsonContractParent<T>
{
    /// <summary>Проверяет дискриминаторы на копии читателя при чтении конкретного типа.</summary>
    void ValidateVariant(Utf8JsonReader reader, JsonSerializerOptions options, string expected);

    /// <summary>Записывает общие поля и проверяет код конкретного варианта.</summary>
    void WriteParentFields(Utf8JsonWriter writer, T value, JsonSerializerOptions options, string expected);
}
