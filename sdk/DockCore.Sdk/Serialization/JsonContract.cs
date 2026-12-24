using DockCore.Sdk.Creation;

namespace DockCore.Sdk.Serialization;

/// <summary>Описывает JSON-контракт типа для генератора исходного кода.</summary>
/// <remarks>
/// Объявите контракт отдельным неуниверсальным partial-классом для генерации вложенного
/// <c>Converter</c>. Без partial генератор только проверяет описание. Вложенные контракты
/// текущей сборки вызываются напрямую, остальные разрешаются через настройки сериализатора.
/// Вариант локального дискриминатора наследует его ключ и общие поля записи.
/// При прямом чтении варианта ключ обязателен. Внешний ключ Flatten остаётся у обёртки.
/// Фабрика должна быть статическим методом или лямбдой без захвата контракта и builder.
/// </remarks>
public abstract class JsonContract<T> : JsonSchema<T>
{
    /// <summary>Описывает поля и способ создания объекта.</summary>
    protected abstract JsonDefinition Configure(JsonBuilder builder);

    /// <summary>Способ создания объекта при чтении.</summary>
    protected enum Creation
    {
        /// <summary>Конструктор без параметров и инициализатор свойств.</summary>
        Initializer,

        /// <summary>Статическая фабрика модели.</summary>
        SelfFactory,
    }

    /// <summary>Операции объектного контракта после выбора способа чтения полей.</summary>
    protected abstract class JsonObjectBuilder : JsonFieldsBuilder<JsonObjectBuilder>
    {
        private protected JsonObjectBuilder() { }

        /// <summary>Завершает описание объекта выбранным способом создания.</summary>
        public abstract JsonDefinition Create(Creation mode);

        /// <summary>Передаёт фабрике значения полей модели по именам свойств.</summary>
        public abstract JsonDefinition Create(Func<ICreationParameters<T>, T> factory);

        /// <summary>Передаёт фабрике вложенный тип Fields с прочитанными свойствами контракта.</summary>
        public abstract JsonDefinition Create<TFields>(Func<TFields, T> factory)
            where TFields : class;
    }

    /// <summary>Начало описания объекта или дискриминатора.</summary>
    protected abstract class JsonBuilder : JsonObjectBuilder
    {
        private protected JsonBuilder() { }

        /// <summary>Начинает описание с полей контракта базового класса из этой сборки.</summary>
        public abstract JsonObjectBuilder Inherit<TContract>();

        /// <summary>Создаёт объект без чтения полей.</summary>
        public abstract JsonDefinition Create(Func<T> factory);

        /// <summary>Выбирает вариант по строковому свойству модели.</summary>
        public abstract JsonDiscriminator Discriminator(Func<T, string> property);
    }
}
