using System.Collections.Immutable;
using DockCore.Json.Generator.Analysis;

namespace DockCore.Json.Generator.Models;

/// <summary>Дополнительные варианты без собственного конвертера базового типа.</summary>
internal sealed class JsonExtensionModel(
    ImmutableArray<JsonVariantModel> cases,
    ImmutableArray<JsonExtensionPoint> externalParents
) : JsonDefinitionModel
{
    internal ImmutableArray<JsonVariantModel> Cases { get; } = cases;
    internal ImmutableArray<JsonExtensionPoint> ExternalParents { get; } = externalParents;
}
