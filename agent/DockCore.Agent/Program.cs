using DockCore.Agent.Modules;
using DockCore.Sdk.Modules;
using DockCore.Shared;

namespace DockCore.Agent;

internal static class Program
{
    public static async Task Main(string[] args)
    {
        HostApplicationBuilder builder = Host.CreateApplicationBuilder(args: args);
        builder.AddDockCoreDefaults();
        builder.Services.AddSingleton<IDockModule, CoreDiagnosticsModule>();
        builder.Services.AddHostedService<ModuleInitializer>();
        builder.Services.AddHostedService<AgentHeartbeatWorker>();

        IHost host = builder.Build();
        await host.RunAsync();
    }
}
