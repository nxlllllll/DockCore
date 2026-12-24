using DockCore.Sdk.Serialization;

namespace DockCore.Shared.Transport.Errors;

internal sealed partial class ModuleNotFoundErrorContract : JsonContract<ModuleNotFoundError>
{
    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    protected override JsonDefinition Configure(JsonBuilder builder)
        => builder.Required(property: static error => error.ModuleId)
            .Create(mode: Creation.Initializer);
}
