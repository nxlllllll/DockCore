using DockCore.Sdk.Identifiers;
using DockCore.Shared.Transport;
using Microsoft.AspNetCore.Http;

namespace DockCore.Tests.Fixtures.SignalR;

/// <summary>Регистрация, полученная тестовым хабом от конкретного клиента.</summary>
internal sealed record AgentRegistration(
    NodeId NodeId,
    string ConnectionId,
    RegisterNodeRequest Request,
    HttpContext Transport
);
