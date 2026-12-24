namespace DockCore.Json.Generator.Models;

internal sealed class JsonRequiredFieldModel(
    string propertyName,
    string propertyType,
    string? jsonName,
    JsonArgumentModel argument
) : JsonFieldModel(
    propertyName: propertyName,
    propertyType: propertyType,
    jsonName: jsonName,
    writeType: argument.Type)
{
    internal override JsonArgumentModel Argument { get; } = argument;
}
