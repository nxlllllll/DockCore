using System.Collections.Immutable;

namespace DockCore.Json.Generator.Models;

/// <summary>Описание объекта в порядке регистрации полей в Configure.</summary>
internal sealed class JsonObjectModel(
    ImmutableArray<JsonFieldModel> fields,
    JsonFactoryModel factory
) : JsonDefinitionModel
{
    internal ImmutableArray<JsonFieldModel> Fields { get; } = fields;
    internal JsonFactoryModel Factory { get; } = factory;

    // Вне Flatten такие поля читаются и записываются как обычные обязательные свойства.
    internal JsonObjectModel? GetStandaloneModel()
    {
        ImmutableArray<JsonFieldModel>.Builder? standalone = null;
        for (int i = 0; i < Fields.Length; i++)
        {
            if (Fields[i] is not JsonFlattenFieldModel { OnlyWhenNested: true } field)
                continue;

            standalone ??= Fields.ToBuilder();
            standalone[i] = new JsonRequiredFieldModel(
                propertyName: field.PropertyName,
                propertyType: field.PropertyType,
                jsonName: null,
                argument: field.Argument
            )
            {
                ReceiverType = field.ReceiverType,
            };
        }

        if (standalone is null)
            return null;

        return new JsonObjectModel(fields: standalone.ToImmutable(), factory: Factory);
    }
}
