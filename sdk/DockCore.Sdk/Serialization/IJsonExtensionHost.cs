using System.Text.Json.Serialization;

namespace DockCore.Sdk.Serialization;

/// <summary>Связывает открытый конвертер с вариантами из подключённых сборок.</summary>
public interface IJsonExtensionHost
{
    /// <summary>Проверяет конфликт с локальным вариантом до исключения дубликата из списка.</summary>
    /// <remarks>Ранее собранные родители проверяют варианты только при привязке.</remarks>
    void ValidateExtension(JsonConverter converter)
        => BindExtensions(converters: [converter]);

    /// <summary>Возвращает конвертер с проверенным набором вариантов для текущих настроек.</summary>
    JsonConverter BindExtensions(IReadOnlyList<JsonConverter> converters);
}
