using DockCore.Sdk.Errors;
using DockCore.Sdk.Serialization;

namespace DockCore.Sdk.Modules.Errors;

/// <summary>Данные ошибки выполнения команды модуля.</summary>
/// <remarks>
/// Передавайте ошибку как <see cref="ModuleError"/>, чтобы локальные поля плагина остались в модуле.
/// <code>
/// JsonSerializerOptions options = DockCoreJsonConfigurator.CreateOptions();
/// string json = JsonSerializer.Serialize&lt;ModuleError&gt;(value: error, options: options);
/// </code>
/// </remarks>
[JsonMappedBy<ModuleErrorContract>]
public record ModuleError : Error
{
    /// <summary>Берёт код из атрибута конкретной ошибки.</summary>
    protected ModuleError() { }

    /// <summary>Принимает код, сгенерированный из атрибута конечного типа ошибки.</summary>
    protected ModuleError(string code)
        : base(code: code, message: code) { }

    internal ModuleError(string code, string message)
        : base(code: code, message: message) { }
}
