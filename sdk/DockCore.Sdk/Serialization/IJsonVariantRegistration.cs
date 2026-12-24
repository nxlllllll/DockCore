using System.Text.Json;

namespace DockCore.Sdk.Serialization;

/// <summary>Проверяет доступность варианта в текущем наборе конвертеров.</summary>
public interface IJsonVariantRegistration
{
    /// <summary>Учитывает удаление и замену конвертера до первого использования настроек.</summary>
    bool IsActive(JsonSerializerOptions options);
}
