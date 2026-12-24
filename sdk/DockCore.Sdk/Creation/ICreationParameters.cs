namespace DockCore.Sdk.Creation;

/// <summary>Значения свойств для создания экземпляра конкретной модели.</summary>
public interface ICreationParameters<TModel>
{
    /// <summary>Возвращает значение по имени свойства с проверкой объявленного типа.</summary>
    TValue Get<TValue>(string name);
}
