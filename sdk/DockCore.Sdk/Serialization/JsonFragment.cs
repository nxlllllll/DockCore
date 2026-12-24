namespace DockCore.Sdk.Serialization;

/// <summary>Описывает переиспользуемые поля без собственной фабрики и конвертера.</summary>
public abstract class JsonFragment<T> : JsonSchema<T>
{
    /// <summary>Задаёт поля, которые попадут в контракт в месте вызова Include.</summary>
    protected abstract JsonDefinition Configure(JsonBuilder builder);

    /// <summary>Описание набора полей для совместимых моделей.</summary>
    protected abstract class JsonBuilder : JsonFieldsBuilder<JsonBuilder>
    {
        private protected JsonBuilder() { }

        /// <summary>Завершает описание фрагмента.</summary>
        public abstract JsonDefinition Build();
    }
}
