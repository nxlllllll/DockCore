namespace DockCore.Shared.Transport;

/// <summary>Регистрация узла при подключении или восстановлении связи с хабом.</summary>
public sealed record RegisterNodeRequest
{
    /// <summary>Сведения о подключённом узле.</summary>
    public required NodeInfo Node { get; init; }

    /// <summary>Манифесты и состояния зарегистрированных на узле модулей.</summary>
    public required IReadOnlyList<ModuleInfo> Modules { get; init; }
}
