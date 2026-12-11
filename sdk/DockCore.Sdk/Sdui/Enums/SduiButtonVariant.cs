namespace DockCore.Sdk.Sdui.Enums;

/// <summary>Визуальный вариант кнопки <c>button</c>.</summary>
public enum SduiButtonVariant
{
    /// <summary>
    /// Основная акцентная кнопка
    /// (заливка цветом <c>accent/primary</c>).
    /// </summary>
    Primary,

    /// <summary>Вторичная кнопка (поверхностная заливка с тонкой рамкой).</summary>
    Secondary,

    /// <summary>
    /// Кнопка опасного действия
    /// (красный акцент <c>status/error</c>).
    /// </summary>
    Destructive,
}
