using DockCore.Sdk.Serialization;

namespace DockCore.Shared.Errors;

internal sealed partial class AgentInvocationFailedErrorContract : JsonContract<AgentInvocationFailedError>
{
    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    protected override JsonDefinition Configure(JsonBuilder builder)
        => builder.Required(property: static error => error.NodeId).Create(mode: Creation.Initializer);
}
