using DockCore.Sdk.Serialization;

namespace DockCore.Shared.Transport.Errors;

internal sealed partial class NodeMismatchErrorContract : JsonContract<NodeMismatchError>
{
    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    protected override JsonDefinition Configure(JsonBuilder builder)
        => builder.Required(property: static error => error.NodeId)
            .Create(mode: Creation.Initializer);
}
