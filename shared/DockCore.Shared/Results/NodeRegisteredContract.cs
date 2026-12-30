using System.Diagnostics.CodeAnalysis;
using DockCore.Sdk.Serialization;

namespace DockCore.Shared.Results;

/// <summary>Успешное подтверждение не содержит дополнительных полей.</summary>
internal sealed partial class NodeRegisteredContract : JsonContract<NodeRegistered>
{
    [ExcludeFromCodeCoverage]
    protected override JsonDefinition Configure(JsonBuilder builder)
        => builder.Create(factory: static () => new NodeRegistered());
}
