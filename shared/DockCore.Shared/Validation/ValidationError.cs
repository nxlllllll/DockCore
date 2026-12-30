using DockCore.Sdk.Serialization;

namespace DockCore.Shared.Validation;

/// <summary>Код, публичное сообщение и путь к полю с ошибкой.</summary>
[JsonMappedBy<ValidationErrorContract>]
public sealed record ValidationError(
    string Code,
    string Message,
    string? PropertyName = null
);
