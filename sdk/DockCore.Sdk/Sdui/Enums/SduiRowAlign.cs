namespace DockCore.Sdk.Sdui.Enums;

/// <summary>
/// Горизонтальное выравнивание дочерних элементов
/// внутри контейнера <c>row</c>.
/// </summary>
public enum SduiRowAlign
{
    /// <summary>Выравнивание элементов по начальному (левому) краю строки.</summary>
    Start,

    /// <summary>Центрирование элементов по горизонтали.</summary>
    Center,

    /// <summary>Выравнивание элементов по конечному (правому) краю строки.</summary>
    End,

    /// <summary>
    /// Равномерное распределение элементов по ширине
    /// с максимальным пространством между ними.
    /// </summary>
    SpaceBetween,
}
