using DockCore.Sdk.Serialization;

namespace DockCore.Sdk.Modules.Errors;

internal sealed partial class ConfirmationRequiredErrorContract : JsonContract<ConfirmationRequiredError>
{
    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    protected override JsonDefinition Configure(JsonBuilder builder)
        => builder.Required(property: static error => error.RequiredInput)
            .Create(mode: Creation.Initializer);
}
