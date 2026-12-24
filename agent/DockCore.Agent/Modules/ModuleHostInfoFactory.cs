using System.Runtime.InteropServices;
using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Modules.Enums;
using DockCore.Sdk.Modules.Models;

namespace DockCore.Agent.Modules;

internal static class ModuleHostInfoFactory
{
    /// <summary>Собирает общие для всех модулей сведения об узле и агенте.</summary>
    public static ModuleHostInfo Create()
    {
        string hostName = Environment.MachineName;
        return new ModuleHostInfo
        {
            NodeId = new NodeId(Value: hostName.ToLowerInvariant()),
            HostName = hostName,
            AgentVersion = typeof(ModuleHostInfoFactory).Assembly.GetName().Version!,
            OperatingSystem = new OperatingSystemInfo
            {
                Platform = GetPlatform(),
                Name = RuntimeInformation.OSDescription,
                Version = Environment.OSVersion.Version,
                CpuArchitecture = RuntimeInformation.OSArchitecture,
                IsElevated = Environment.IsPrivilegedProcess,
            },
        };
    }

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
