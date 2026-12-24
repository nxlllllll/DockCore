using DockCore.Sdk.Serialization;

namespace DockCore.Sdk.Modules.Errors;

internal sealed partial class UnknownCommandErrorContract : JsonContract<UnknownCommandError>
{
    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    protected override JsonDefinition Configure(JsonBuilder builder)
    {
        return builder.Required(property: static error => error.Command)
            .Optional(property: static error => error.ModuleId)
            .Create(mode: Creation.Initializer);
    }
}
