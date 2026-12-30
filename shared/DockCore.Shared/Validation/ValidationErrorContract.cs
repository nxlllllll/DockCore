using DockCore.Sdk.Serialization;

namespace DockCore.Shared.Validation;

/// <summary>Требует код и сообщение для каждого нарушения, путь к полю необязателен.</summary>
internal sealed partial class ValidationErrorContract : JsonContract<ValidationError>
{
    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    protected override JsonDefinition Configure(JsonBuilder builder)
        => builder.Required(property: static error => error.Code)
            .Required(property: static error => error.Message)
            .Optional(property: static error => error.PropertyName)
            .Create<Fields>(factory: CreateError);

    private static ValidationError CreateError(Fields fields) => new ValidationError(
        Code: fields.Code,
        Message: fields.Message,
        PropertyName: fields.PropertyName
    );
}
