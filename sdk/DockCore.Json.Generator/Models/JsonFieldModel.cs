namespace DockCore.Json.Generator.Models;

/// <summary>Свойство модели и явное имя в JSON, если оно задано.</summary>
internal abstract class JsonFieldModel(
    string propertyName,
    string propertyType,
    string? jsonName,
    string? writeType = null)
{
    internal virtual JsonArgumentModel? Argument => null;
    internal string PropertyName { get; } = propertyName;
    internal string PropertyType { get; } = propertyType;
    internal string WriteType { get; } = writeType ?? propertyType;
    // Поле из фрагмента может быть реализовано явно через интерфейс.
    internal string? ReceiverType { get; set; }
    internal string? JsonName { get; } = jsonName;
}
