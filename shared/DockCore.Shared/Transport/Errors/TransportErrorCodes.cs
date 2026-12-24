namespace DockCore.Shared.Transport.Errors;

/// <summary>Стабильные коды ошибок маршрутизации запросов агента.</summary>
public static class TransportErrorCodes
{
    /// <summary>Запрос адресован другому узлу.</summary>
    public const string NodeMismatch = "node_mismatch";

    /// <summary>На узле нет запрошенного модуля.</summary>
    public const string ModuleNotFound = "module_not_found";

    /// <summary>Модуль зарегистрирован, но не принимает запросы.</summary>
    public const string ModuleUnavailable = "module_unavailable";
}
