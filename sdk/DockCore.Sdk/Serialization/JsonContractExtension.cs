namespace DockCore.Sdk.Serialization;

/// <summary>Описывает дополнительные варианты открытого JSON-дискриминатора.</summary>
/// <remarks>
/// Объявите расширение отдельным partial-классом. Для каждого варианта нужен свой
/// partial-контракт в той же сборке. Правила сравнения и обработки неизвестных значений
/// задаёт исходный контракт.
/// </remarks>
public abstract class JsonContractExtension<T>
{
    /// <summary>Перечисляет варианты для анализа при компиляции.</summary>
    protected abstract JsonDefinition Configure(JsonBuilder builder);

    /// <summary>Позволяет продолжить цепочку после добавления первого варианта.</summary>
    protected abstract class JsonDefinition : JsonBuilder
    {
        private protected JsonDefinition() { }
    }

    /// <summary>Добавляет варианты к существующему дискриминатору.</summary>
    protected abstract class JsonBuilder
    {
        private protected JsonBuilder() { }

        /// <summary>Связывает значение дискриминатора с конкретным типом.</summary>
        public abstract JsonDefinition On<TVariant>(string value) where TVariant : T;

        /// <summary>Ищет атрибуты вариантов в сборке расширения.</summary>
        public abstract JsonDefinition FromAttribute<TAttribute>() where TAttribute : Attribute;
    }
}
