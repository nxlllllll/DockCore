namespace DockCore.Sdk.Sdui.Enums;

/// <summary>
/// Типографический стиль текстовой ноды <c>text</c>
/// из шкалы Inter / JetBrains Mono.
/// </summary>
public enum SduiTextStyle
{
    /// <summary>Заголовок карточки или секции (Inter SemiBold).</summary>
    Title,

    /// <summary>
    /// Подзаголовок или вторичная строка контекста
    /// (Inter Medium).
    /// </summary>
    Subtitle,

    /// <summary>Основной описательный текст (Inter Regular).</summary>
    Body,

    /// <summary>
    /// Компактная подпись элемента управления или поля
    /// (Inter Medium).
    /// </summary>
    Label,

    /// <summary>
    /// Моноширинный стиль для IP-адресов, путей,
    /// метрик и имён контейнеров (JetBrains Mono).
    /// </summary>
    Mono,

    /// <summary>
    /// Мелкая служебная подпись или временная метка
    /// (Inter Regular).
    /// </summary>
    Caption,
}
