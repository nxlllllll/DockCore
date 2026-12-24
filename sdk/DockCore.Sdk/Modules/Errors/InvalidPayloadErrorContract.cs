using DockCore.Sdk.Serialization;

namespace DockCore.Sdk.Modules.Errors;

internal sealed partial class InvalidPayloadErrorContract : JsonContract<InvalidPayloadError>
{
    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    protected override JsonDefinition Configure(JsonBuilder builder)
    {
        return builder.Required(property: static error => error.Reason)
            .Optional(property: static error => error.FieldName)
            .Create(mode: Creation.Initializer);
    }
}
