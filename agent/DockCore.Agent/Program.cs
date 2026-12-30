using DockCore.Agent.Authentication;
using DockCore.Agent.Modules;
using DockCore.Agent.SignalR;
using DockCore.Shared;

namespace DockCore.Agent;

internal static class Program
{
    public static async Task Main(string[] args)
    {
        HostApplicationBuilder builder = CreateBuilder(
            args: args,
            applicationDirectory: AppContext.BaseDirectory
        );
        builder.AddDockCoreDefaults();
        builder.Services.AddNodeCredentials();
        builder.Services.AddDockCoreModules();
        builder.Services.AddAgentSignalR(configuration: builder.Configuration);

        IHost host = builder.Build();
        await host.RunAsync();
    }

    internal static HostApplicationBuilder CreateBuilder(
        string[] args,
        string applicationDirectory
    ) => Host.CreateApplicationBuilder(settings: new HostApplicationBuilderSettings
    {
        Args = args,
        Configuration = new ConfigurationManager
        {
            [HostDefaults.ContentRootKey] = applicationDirectory,
        },
    });
}
