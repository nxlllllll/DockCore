using DockCore.Sdk.Serialization;

namespace DockCore.Shared.Errors;

/// <summary>Сохраняет все нарушения правил в ответе об отказе.</summary>
internal sealed partial class ValidationFailedErrorContract : JsonContract<ValidationFailedError>
{
    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    protected override JsonDefinition Configure(JsonBuilder builder)
        => builder.Required(property: static error => error.Errors).Create<Fields>(factory: CreateError);

    private static ValidationFailedError CreateError(Fields fields)
        => new ValidationFailedError(errors: fields.Errors);
}
