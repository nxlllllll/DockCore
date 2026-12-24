namespace DockCore.Json.Generator.Models;

internal sealed class JsonOptionalFieldModel(
    string propertyName,
    string propertyType,
    string? jsonName,
    string writeType,
    JsonArgumentModel argument,
    string? derivedType,
    string? collectionItemType
) : JsonFieldModel(
    propertyName: propertyName,
    propertyType: propertyType,
    jsonName: jsonName,
    writeType: writeType)
{
    internal override JsonArgumentModel Argument { get; } = argument;
    internal string? DerivedType { get; } = derivedType;
    internal string? CollectionItemType { get; } = collectionItemType;
    internal bool IgnoreEmpty => CollectionItemType is not null;
}
