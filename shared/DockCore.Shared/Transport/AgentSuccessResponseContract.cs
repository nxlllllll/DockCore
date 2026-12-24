using DockCore.Sdk.Modules.Results;
using DockCore.Sdk.Serialization;

namespace DockCore.Shared.Transport;

internal sealed partial class AgentSuccessResponseContract : JsonContract<ModuleActionSuccessResult>
{
    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    protected override JsonDefinition Configure(JsonBuilder builder)
    {
        return builder.Required(property: static result => result.Screen)
            .Optional(property: static result => result.Message)
            .Create<Fields>(factory: static fields => ModuleActionResult.Success(
                screen: fields.Screen,
                message: fields.Message
            ));
    }
}
