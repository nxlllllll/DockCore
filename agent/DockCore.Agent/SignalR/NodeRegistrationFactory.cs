using DockCore.Agent.Modules;
using DockCore.Sdk.Modules;
using DockCore.Sdk.Modules.Models;
using DockCore.Shared.Transport;

namespace DockCore.Agent.SignalR;

internal sealed class NodeRegistrationFactory(ModuleHostInfo host, IModuleRegistry registry)
{
    /// <summary>Собирает сведения об узле и текущих состояниях всех модулей.</summary>
    public RegisterNodeRequest Create() => new RegisterNodeRequest
    {
        Node = new NodeInfo
        {
            NodeId = host.NodeId,
            HostName = host.HostName,
            Platform = host.OperatingSystem.Platform,
            AgentVersion = host.AgentVersion,
            SdkVersion = typeof(IDockModule).Assembly.GetName().Version!,
        },
        Modules = registry.Modules,
    };
}
