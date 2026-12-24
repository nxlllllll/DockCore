namespace DockCore.Sdk.Creation;

/// <summary>Модель с собственной фабрикой создания из именованных параметров.</summary>
public interface ISelfCreator<TSelf> where TSelf : ISelfCreator<TSelf>
{
    /// <summary>Создаёт экземпляр модели из значений её свойств.</summary>
    static abstract TSelf Create(ICreationParameters<TSelf> parameters);
}
