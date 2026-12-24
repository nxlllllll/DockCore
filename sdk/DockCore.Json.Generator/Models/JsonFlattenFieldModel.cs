namespace DockCore.Json.Generator.Models;

internal sealed class JsonFlattenFieldModel(
    string propertyName,
    string propertyType,
    JsonArgumentModel argument,
    string targetKey,
    bool onlyWhenNested,
    string? discriminator,
    JsonVariantsModel? variants
) : JsonFieldModel(
    propertyName: propertyName,
    propertyType: propertyType,
    jsonName: null)
{
    internal override JsonArgumentModel Argument { get; } = argument;
    internal string TargetKey { get; } = targetKey;
    internal bool OnlyWhenNested { get; } = onlyWhenNested;
    internal string? Discriminator { get; } = discriminator;
    internal JsonVariantsModel? Variants { get; } = variants;
}
