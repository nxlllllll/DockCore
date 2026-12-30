using DockCore.Sdk.Errors;
using DockCore.Sdk.Serialization;

namespace DockCore.Shared.Errors;

/// <summary>Причина отказа в выполнении операции.</summary>
[JsonMappedBy<OperationErrorContract>]
public record OperationError : Error
{
    /// <summary>Определяет код по атрибуту ошибки.</summary>
    protected OperationError() { }

    internal OperationError(string code)
        : base(code: code, message: code) { }

    internal OperationError(string code, string message)
        : base(code: code, message: message) { }
}
