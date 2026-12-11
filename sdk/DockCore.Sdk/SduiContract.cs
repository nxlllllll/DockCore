namespace DockCore.Sdk;

/// <summary>Константы версии контракта Server-Driven UI (SDUI).</summary>
public static class SduiContract
{
    /// <summary>
    /// Строковый идентификатор версии контракта
    /// (используется в health-эндпоинте и маршрутах).
    /// </summary>
    public const string Version = "v1";

    /// <summary>
    /// Числовой номер версии контракта,
    /// передаваемый в JSON-конвертах SDUI.
    /// </summary>
    public const int VersionNumber = 1;
}
