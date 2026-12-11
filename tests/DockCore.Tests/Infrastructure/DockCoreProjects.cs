using DockCore.Sdk;
using DockCore.Shared;
using ReflectionAssembly = System.Reflection.Assembly;

namespace DockCore.Tests.Infrastructure;

/// <summary>
/// Единый справочник имён сборок, путей исходников и загруженных сборок проектов DockCore для тестов.
/// </summary>
internal static class DockCoreProjects
{
    public const string SolutionFileName = "DockCore.slnx";

    public const string SdkAssemblyName = "DockCore.Sdk";
    public const string SharedAssemblyName = "DockCore.Shared";
    public const string ApiAssemblyName = "DockCore.ControlPlane.Api";
    public const string AgentAssemblyName = "DockCore.Agent";

    public const string SdkRootDirectory = "sdk";
    public const string SharedRootDirectory = "shared";
    public const string BackendRootDirectory = "backend";
    public const string AgentRootDirectory = "agent";
    public const string ModulesRootDirectory = "modules";
    public const string TestsRootDirectory = "tests";

    public static readonly string[] SourceRootDirectories =
    [
        SdkRootDirectory,
        SharedRootDirectory,
        BackendRootDirectory,
        AgentRootDirectory,
        ModulesRootDirectory,
        TestsRootDirectory,
    ];

    public static readonly ReflectionAssembly SdkAssembly = typeof(SduiContract).Assembly;
    public static readonly ReflectionAssembly SharedAssembly = typeof(HostApplicationBuilderExtensions).Assembly;
    public static readonly ReflectionAssembly ApiAssembly = ReflectionAssembly.Load(assemblyString: ApiAssemblyName);
    public static readonly ReflectionAssembly AgentAssembly = ReflectionAssembly.Load(assemblyString: AgentAssemblyName);
}
