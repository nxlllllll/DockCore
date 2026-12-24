namespace DockCore.Json.Generator.Models;

internal sealed class JsonDiscriminatorModel(
    string propertyName,
    JsonVariantsModel variants,
    bool allowsExtensions
) : JsonDefinitionModel
{
    internal string PropertyName { get; } = propertyName;
    internal JsonVariantsModel Variants { get; } = variants;
    internal bool AllowsExtensions { get; } = allowsExtensions;
}
