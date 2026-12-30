using DockCore.Sdk.Serialization;

namespace DockCore.Shared.Errors;

internal sealed partial class AlreadyRegisteredErrorContract : JsonContract<AlreadyRegisteredError>
{
    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    protected override JsonDefinition Configure(JsonBuilder builder)
        => builder.Create(mode: Creation.Initializer);
}
