using DockCore.Sdk.Modules.Results;
using DockCore.Sdk.Serialization;

namespace DockCore.Shared.Transport;

/// <summary>Выбирает вариант ответа агента по полю type плоского JSON-объекта.</summary>
internal sealed partial class AgentResponseContract : JsonContract<AgentResponse>
{
    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    protected override JsonDefinition Configure(JsonBuilder builder)
    {
        return builder.Flatten(
            property: static response => response.Result,
            discriminator: AgentResponseTypes.PropertyName,
            variants: static variants => variants
                .On<ModuleActionSuccessResult>(value: AgentResponseTypes.Success)
                .On<ModuleActionFailedResult>(value: AgentResponseTypes.Error)
                .OnUnknown(handler: ThrowUnknownResponseTypeException)
        ).Create<Fields>(factory: static fields => new AgentResponse(
            result: fields.Result
        ));
    }

    private static ModuleActionResult ThrowUnknownResponseTypeException(UnknownDiscriminatorContext context)
        => throw new UnknownResponseTypeException(responseType: context.Value);
}
