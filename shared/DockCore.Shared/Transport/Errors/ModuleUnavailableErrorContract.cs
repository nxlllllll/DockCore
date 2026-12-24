using DockCore.Sdk.Serialization;

namespace DockCore.Shared.Transport.Errors;

internal sealed partial class ModuleUnavailableErrorContract : JsonContract<ModuleUnavailableError>
{
    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    protected override JsonDefinition Configure(JsonBuilder builder)
        => builder.Required(property: static error => error.ModuleId)
            .Required(property: static error => error.State)
            .Create(mode: Creation.Initializer);
}
