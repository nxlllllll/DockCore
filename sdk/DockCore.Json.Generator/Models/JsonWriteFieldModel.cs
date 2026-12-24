namespace DockCore.Json.Generator.Models;

internal sealed class JsonWriteFieldModel(
    string propertyName,
    string propertyType,
    string? jsonName,
    string writeType
) : JsonFieldModel(
    propertyName: propertyName,
    propertyType: propertyType,
    jsonName: jsonName,
    writeType: writeType
);
