using System.Text.Json.Serialization;
using DockCore.Sdk.Errors;

namespace DockCore.Sdk.Modules.Errors;

/// <summary>Данные ошибки выполнения команды модуля.</summary>
/// <remarks>
/// Передавайте ошибку как <see cref="ModuleError"/>, чтобы локальные поля плагина остались в модуле.
/// <code>
/// JsonSerializerOptions options = DockCoreJsonConfigurator.CreateOptions();
/// string json = JsonSerializer.Serialize&lt;ModuleError&gt;(value: error, options: options);
/// </code>
/// </remarks>
[JsonConverter(converterType: typeof(ModuleErrorJsonConverter))]
public record ModuleError
{
    /// <summary>Сохраняет только код и сообщение неизвестной ошибки.</summary>
    internal ModuleError(string code, string message)
    {
        Code = code;
        Message = message;
    }

    /// <summary>Берёт код из атрибута конкретной ошибки.</summary>
    protected ModuleError()
    {
        Code = ErrorCodeAttribute.GetCode(type: GetType());
        Message = Code;
    }

    /// <summary>Код ошибки в JSON.</summary>
    public string Code { get; }

    /// <summary>Публичное описание ошибки без локальной диагностики.</summary>
    public virtual string Message { get; }
}
