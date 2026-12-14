using System.Runtime.InteropServices;
using DockCore.Sdk.Modules;
using DockCore.Sdk.Modules.Enums;
using DockCore.Sdk.Modules.Models;

namespace DockCore.Agent.Modules;

/// <summary>Передаёт встроенным модулям сведения об узле при запуске агента.</summary>
internal sealed class ModuleInitializer(IEnumerable<IDockModule> modules) : IHostedService
{
    /// <inheritdoc />
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        string hostName = Environment.MachineName;
        ModuleHostInfo host = new ModuleHostInfo
        {
            NodeId = hostName.ToLowerInvariant(),
            HostName = hostName,
            AgentVersion = typeof(ModuleInitializer).Assembly.GetName().Version!,
            OperatingSystem = new OperatingSystemInfo
            {
                Platform = GetPlatform(),
                Name = RuntimeInformation.OSDescription,
                Version = Environment.OSVersion.Version,
                CpuArchitecture = RuntimeInformation.OSArchitecture,
                IsElevated = Environment.IsPrivilegedProcess,
            },
        };

        foreach (IDockModule module in modules)
            await module.InitializeAsync(host: host, cancellationToken: cancellationToken);
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken)
        => Task.CompletedTask;

    private static ModulePlatforms GetPlatform()
    {
        if (OperatingSystem.IsWindows())
            return ModulePlatforms.Windows;

        if (OperatingSystem.IsLinux())
            return ModulePlatforms.Linux;

        if (OperatingSystem.IsMacOS())
            return ModulePlatforms.MacOs;

        return ModulePlatforms.None;
    }
}
