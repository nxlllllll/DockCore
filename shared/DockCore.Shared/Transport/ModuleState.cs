namespace DockCore.Shared.Transport;

/// <summary>Состояние модуля на управляемом узле.</summary>
public enum ModuleState
{
    /// <summary>Модуль зарегистрирован и ожидает инициализации.</summary>
    Created,

    /// <summary>Выполняется инициализация модуля.</summary>
    Initializing,

    /// <summary>Модуль готов принимать запросы.</summary>
    Running,

    /// <summary>Модуль завершает активные вызовы.</summary>
    Stopping,

    /// <summary>Модуль остановлен.</summary>
    Stopped,

    /// <summary>Инициализация модуля завершилась ошибкой.</summary>
    Faulted,
}
