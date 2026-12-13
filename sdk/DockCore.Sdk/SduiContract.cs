using System.Reflection;

namespace DockCore.Sdk;

/// <summary>Версия SDK и контракта Server-Driven UI (SDUI), читаемая из AssemblyInfo.</summary>
public static class SduiContract
{
    /// <summary>Версия сборки <c>DockCore.Sdk</c> и контракта SDUI.</summary>
    public static Version Version { get; } = ResolveVersion();

    private static Version ResolveVersion()
    {
        Version assemblyVersion = typeof(SduiContract).Assembly.GetName().Version ??
            throw new InvalidOperationException(message: "DockCore.Sdk assembly version metadata is missing.");

        return assemblyVersion;
    }
}
