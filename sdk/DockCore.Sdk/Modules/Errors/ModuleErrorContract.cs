using DockCore.Sdk.Errors;
using DockCore.Sdk.Serialization;

namespace DockCore.Sdk.Modules.Errors;

/// <summary>Публикует только известные поля ошибок SDK, код и сообщение ошибок плагинов.</summary>
internal sealed partial class ModuleErrorContract : JsonContract<ModuleError>
{
    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    protected override JsonDefinition Configure(JsonBuilder builder)
    {
        return builder.Discriminator(property: static error => error.Code)
            .FromAttribute<ErrorCodeAttribute>()
            .AllowExtensions()
            .IgnoreCase()
            .Write(property: static error => error.Message)
            .OnUnknown(configure: static unknown => unknown
                .Required(property: static error => error.Message)
                .Create<UnknownFields>(factory: CreateError)
            );
    }

    private static ModuleError CreateError(
        UnknownDiscriminatorContext context,
        UnknownFields fields
    ) => new ModuleError(
        code: context.Value,
        message: fields.Message
    );
}
