namespace DockCore.Json.Generator.Models;

/// <summary>Способ создания объекта и сведения о явно указанной фабрике.</summary>
internal sealed class JsonFactoryModel(
    JsonCreationKind kind,
    string? expression = null,
    string? delegateType = null,
    string? method = null)
{
    internal const string FieldsName = "Fields";
    internal const string UnknownFieldsName = "UnknownFields";

    internal JsonCreationKind Kind { get; } = kind;
    internal string? Expression { get; } = expression;
    internal string? DelegateType { get; } = delegateType;
    internal string? Method { get; } = method;
}
