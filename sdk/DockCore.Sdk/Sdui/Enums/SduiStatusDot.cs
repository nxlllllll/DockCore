namespace DockCore.Sdk.Sdui.Enums;

/// <summary>
/// Индикатор состояния (точка) на аватаре узла
/// или в начале строки списка <c>list_row</c>.
/// </summary>
public enum SduiStatusDot
{
    /// <summary>Узел или сервис работает штатно (зелёный индикатор).</summary>
    Ok,

    /// <summary>Есть предупреждение или деградация (янтарный индикатор).</summary>
    Warn,

    /// <summary>Критическая ошибка или сбой (красный индикатор).</summary>
    Error,

    /// <summary>
    /// Узел недоступен или не в сети
    /// (приглушённый серый индикатор).
    /// </summary>
    Offline,
}
