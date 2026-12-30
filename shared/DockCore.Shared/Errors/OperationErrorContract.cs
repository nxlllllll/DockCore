using DockCore.Sdk.Errors;
using DockCore.Sdk.Serialization;

namespace DockCore.Shared.Errors;

/// <summary>Читает ошибки операций и сохраняет код и сообщение неизвестных ошибок.</summary>
internal sealed partial class OperationErrorContract : JsonContract<OperationError>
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

    private static OperationError CreateError(
        UnknownDiscriminatorContext context,
        UnknownFields fields
    ) => new OperationError(
        code: context.Value,
        message: fields.Message
    );
}
