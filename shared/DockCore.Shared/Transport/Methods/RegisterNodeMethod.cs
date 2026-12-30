using DockCore.Shared.Results;

namespace DockCore.Shared.Transport.Methods;

/// <summary>Метод регистрации узла и его модулей на текущем соединении.</summary>
public sealed class RegisterNodeMethod : HubMethod<RegisterNodeRequest, RegisterNodeResult>
{
    /// <summary>Протокольное имя метода для атрибута хаба.</summary>
    public const string MethodName = "RegisterNode";

    private RegisterNodeMethod()
    { }

    /// <summary>Единственный экземпляр описания метода регистрации узла.</summary>
    public static RegisterNodeMethod Instance { get; } = new RegisterNodeMethod();

    /// <inheritdoc />
    public override string Name => MethodName;
}
