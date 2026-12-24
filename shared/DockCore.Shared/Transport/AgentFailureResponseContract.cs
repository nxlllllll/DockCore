using DockCore.Sdk.Modules.Results;
using DockCore.Sdk.Serialization;

namespace DockCore.Shared.Transport;

internal sealed partial class AgentFailureResponseContract : JsonContract<ModuleActionFailedResult>
{
    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    protected override JsonDefinition Configure(JsonBuilder builder)
        => builder.Flatten(property: static result => result.Error, onlyWhenNested: true)
            .Create<Fields>(factory: static fields => ModuleActionResult.Failure(error: fields.Error));
}
