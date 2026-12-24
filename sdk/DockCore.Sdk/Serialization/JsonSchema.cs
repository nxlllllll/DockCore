using System.Collections;
using DockCore.Sdk.Creation;

namespace DockCore.Sdk.Serialization;

/// <summary>Общие операции описания JSON-полей контрактов и фрагментов.</summary>
public abstract class JsonSchema<T>
{
    private protected JsonSchema() { }

    /// <summary>Завершённое описание объекта или выбора его варианта.</summary>
    protected abstract class JsonDefinition
    {
        private protected JsonDefinition() { }
    }

    /// <summary>Сохраняет вывод типа для значимых свойств без Nullable.</summary>
    protected delegate TValue ValueSelector<TValue>(T instance) where TValue : struct;

    /// <summary>Настраивает поля, значения которых доступны фабрике.</summary>
    protected abstract class JsonReadFieldsBuilder<TBuilder>
    {
        private protected JsonReadFieldsBuilder() { }

        /// <summary>Требует наличия свойства и значения, отличного от null.</summary>
        public abstract TBuilder Required<TProperty>(Func<T, TProperty> property, string? name = null)
            where TProperty : notnull;

        /// <summary>Возвращает null при отсутствии ссылочного свойства.</summary>
        public abstract TBuilder Optional<TProperty>(Func<T, TProperty?> property, string? name = null)
            where TProperty : class;

        /// <summary>Передаёт null при отсутствии свойства значимого типа.</summary>
        public abstract TBuilder Optional<TProperty>(ValueSelector<TProperty> property, string? name = null)
            where TProperty : struct;

        /// <summary>Сохраняет тип свойства, уже допускающего null.</summary>
        public abstract TBuilder Optional<TProperty>(Func<T, TProperty?> property, string? name = null)
            where TProperty : struct;

        /// <summary>Выбирает необязательное свойство указанного подтипа.</summary>
        public abstract TBuilder Optional<TDerived, TProperty>(Func<TDerived, TProperty?> property, string? name = null)
            where TDerived : T
            where TProperty : class;

        /// <summary>Читает необязательное свойство значимого типа у подтипа.</summary>
        public abstract TBuilder Optional<TDerived, TProperty>(Func<TDerived, TProperty?> property, string? name = null)
            where TDerived : T
            where TProperty : struct;

        /// <summary>Разворачивает свойства вложенного объекта в текущий объект.</summary>
        public abstract TBuilder Flatten<TProperty>(Func<T, TProperty> property)
            where TProperty : notnull;
    }

    /// <summary>Общие операции записи полей объекта и фрагмента.</summary>
    protected abstract class JsonFieldsBuilder<TBuilder> : JsonReadFieldsBuilder<TBuilder>
    {
        private protected JsonFieldsBuilder() { }

        /// <summary>Добавляет поля фрагмента из этой сборки в месте вызова.</summary>
        public abstract TBuilder Include<TFragment>();

        /// <summary>Записывает свойство без передачи в фабрику.</summary>
        public abstract TBuilder Write<TProperty>(Func<T, TProperty> property, string? name = null);

        /// <summary>Позволяет пропустить пустую коллекцию при записи.</summary>
        public abstract TBuilder Optional<TCollection>(
            Func<T, TCollection?> property,
            bool ignoreEmpty,
            string? name = null)
            where TCollection : class, IEnumerable;

        /// <summary>При onlyWhenNested сохраняет отдельное поле вне родительского объекта.</summary>
        public abstract TBuilder Flatten<TProperty>(Func<T, TProperty> property, bool onlyWhenNested)
            where TProperty : notnull;

        /// <summary>Разворачивает вариант объекта с внешним дискриминатором.</summary>
        public abstract TBuilder Flatten<TProperty>(
            Func<T, TProperty> property,
            string discriminator,
            Func<JsonSchema<TProperty>.JsonDiscriminator, JsonSchema<TProperty>.JsonDefinition> variants)
            where TProperty : notnull;
    }

    /// <summary>Читает данные для фабрики неизвестного варианта.</summary>
    protected abstract class JsonReaderBuilder : JsonReadFieldsBuilder<JsonReaderBuilder>
    {
        private protected JsonReaderBuilder() { }

        /// <summary>Выбирает вариант объекта по строковому свойству модели.</summary>
        public abstract JsonReaderDiscriminator Discriminator(Func<T, string> property);

        /// <summary>Разворачивает вложенный вариант без операций записи.</summary>
        public abstract JsonReaderBuilder Flatten<TProperty>(
            Func<T, TProperty> property,
            string discriminator,
            Func<JsonSchema<TProperty>.JsonReaderDiscriminator, JsonSchema<TProperty>.JsonDefinition> variants)
            where TProperty : notnull;

        /// <summary>Передаёт фабрике контекст неизвестного варианта и прочитанные поля.</summary>
        public abstract JsonDefinition Create(Func<UnknownDiscriminatorContext, ICreationParameters<T>, T> factory);

        /// <summary>Передаёт фабрике контекст и свойства вложенного типа UnknownFields.</summary>
        public abstract JsonDefinition Create<TFields>(Func<UnknownDiscriminatorContext, TFields, T> factory)
            where TFields : class;
    }

    /// <summary>Описывает соответствия между ключами и типами.</summary>
    protected abstract class JsonVariants<TBuilder> : JsonDefinition
    {
        private protected JsonVariants() { }

        /// <summary>Связывает значение дискриминатора с конкретным типом.</summary>
        public abstract TBuilder On<TVariant>(string value) where TVariant : T;

        /// <summary>Берёт значения из строкового аргумента атрибута на типах вариантов.</summary>
        public abstract TBuilder FromAttribute<TAttribute>() where TAttribute : Attribute;

        /// <summary>Сравнивает значения дискриминатора без учёта регистра.</summary>
        public abstract TBuilder IgnoreCase();

        /// <summary>Обрабатывает неизвестное значение без чтения дополнительных полей.</summary>
        public abstract JsonDefinition OnUnknown(Func<UnknownDiscriminatorContext, T> handler);

        /// <summary>Передаёт контекст и явно описанные поля неизвестного варианта.</summary>
        public abstract JsonDefinition OnUnknown(Func<JsonReaderBuilder, JsonDefinition> configure);
    }

    /// <summary>Варианты для чтения без настройки записи.</summary>
    protected abstract class JsonReaderDiscriminator : JsonVariants<JsonReaderDiscriminator>
    {
        private protected JsonReaderDiscriminator() { }
    }

    /// <summary>Выбор варианта при чтении и записи.</summary>
    protected abstract class JsonDiscriminator : JsonVariants<JsonDiscriminator>
    {
        private protected JsonDiscriminator() { }

        /// <summary>Разрешает расширения дискриминатора, заданного свойством модели.</summary>
        public abstract JsonDiscriminator AllowExtensions();

        /// <summary>Записывает общее свойство всех вариантов без чтения из JSON.</summary>
        public abstract JsonDiscriminator Write<TProperty>(Func<T, TProperty> property, string? name = null);
    }
}
