using DockCore.Sdk.Serialization;

namespace DockCore.Shared.Transport;

internal sealed partial class ModuleInfoContract : JsonContract<ModuleInfo>
{
    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    protected override JsonDefinition Configure(JsonBuilder builder)
        => builder.Required(property: static module => module.Manifest)
            .Required(property: static module => module.State)
            .Create(mode: Creation.Initializer);
}
