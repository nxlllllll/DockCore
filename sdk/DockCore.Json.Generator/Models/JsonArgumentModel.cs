namespace DockCore.Json.Generator.Models;

/// <summary>Номер локальной переменной и тип прочитанного значения. Optional может добавлять null.</summary>
internal sealed class JsonArgumentModel(
    int index,
    string type,
    string runtimeType)
{
    internal int Index { get; } = index;
    internal string RuntimeType { get; } = runtimeType;
    internal string Type { get; } = type;
}
