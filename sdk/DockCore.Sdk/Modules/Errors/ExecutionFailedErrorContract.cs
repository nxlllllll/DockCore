using DockCore.Sdk.Serialization;

namespace DockCore.Sdk.Modules.Errors;

internal sealed partial class ExecutionFailedErrorContract : JsonContract<ExecutionFailedError>
{
    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    protected override JsonDefinition Configure(JsonBuilder builder)
    {
        return builder.Required(property: static error => error.Operation)
            .Required(property: static error => error.Reason)
            .Create(mode: Creation.Initializer);
    }
}
