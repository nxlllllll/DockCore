using System.Collections.Immutable;

namespace DockCore.Json.Generator.Models;

internal sealed class JsonVariantsModel(
    ImmutableArray<JsonVariantModel> cases,
    bool ignoreCase,
    ImmutableArray<JsonFieldModel> writeFields,
    JsonObjectModel? onUnknown)
{
    internal ImmutableArray<JsonVariantModel> Cases { get; } = cases;
    internal bool IgnoreCase { get; } = ignoreCase;
    internal ImmutableArray<JsonFieldModel> WriteFields { get; } = writeFields;
    internal JsonObjectModel? OnUnknown { get; } = onUnknown;
}
