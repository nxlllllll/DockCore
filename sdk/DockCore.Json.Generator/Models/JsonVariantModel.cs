namespace DockCore.Json.Generator.Models;

internal sealed class JsonVariantModel(
    string value,
    string targetType,
    string targetKey,
    int inheritanceDepth)
{
    internal string Value { get; } = value;
    internal string TargetType { get; } = targetType;
    internal string TargetKey { get; } = targetKey;
    internal int InheritanceDepth { get; } = inheritanceDepth;
}
