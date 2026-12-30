namespace DockCore.ControlPlane.Api.Authentication;

/// <summary>Параметры аутентификации агентов Control Plane.</summary>
internal static class NodeAuthenticationDefaults
{
    /// <summary>Схема проверки индивидуального токена узла.</summary>
    public const string Scheme = "NodeToken";

    /// <summary>Политика доступа для подключений агентов.</summary>
    public const string Policy = "Agent";
}
