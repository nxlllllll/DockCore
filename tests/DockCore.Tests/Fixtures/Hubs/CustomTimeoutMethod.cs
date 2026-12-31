using DockCore.Shared.Transport;
using DockCore.Shared.Transport.Methods;

namespace DockCore.Tests.Fixtures.Hubs;

/// <summary>Тестовый клиентский метод с настраиваемым таймаутом.</summary>
internal sealed class CustomTimeoutMethod(TimeSpan? timeout)
    : ClientMethod<SduiScreenRequest, AgentResponse>
{
    /// <inheritdoc />
    public override string Name => "CustomTimeout";

    /// <inheritdoc />
    public override TimeSpan? Timeout => timeout;
}
