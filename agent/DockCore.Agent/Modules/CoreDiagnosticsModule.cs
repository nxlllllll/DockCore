using System.Globalization;
using System.Reflection;
using System.Runtime;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DockCore.Sdk;
using DockCore.Sdk.Modules;
using DockCore.Sdk.Modules.Enums;
using DockCore.Sdk.Modules.Models;
using DockCore.Sdk.Modules.Results;
using DockCore.Sdk.Sdui.Actions;
using DockCore.Sdk.Sdui.Models;
using DockCore.Sdk.Sdui.Nodes;

namespace DockCore.Agent.Modules;

/// <summary>Показывает сведения об окружении и готовит отчёт для поддержки.</summary>
public sealed class CoreDiagnosticsModule(TimeProvider timeProvider) : IDockModule
{
    private static readonly Assembly AgentAssembly = typeof(CoreDiagnosticsModule).Assembly;
    private static readonly string SdkVersion = typeof(IDockModule).Assembly.GetName().Version!.ToString();
    private static readonly string BuildConfiguration =
        AgentAssembly.GetCustomAttribute<AssemblyConfigurationAttribute>()?.Configuration ?? "Unknown";
    private static readonly string Commit = GetCommit();

    private readonly long _startedAt = timeProvider.GetTimestamp();
    private readonly DateTimeOffset _startedLocal = timeProvider.GetLocalNow();
    private ModuleHostInfo _host = null!;

    /// <inheritdoc />
    public ModuleManifest Manifest { get; } = new ModuleManifest
    {
        Id = "core.diagnostics",
        DisplayName = "CoreDiagnostics",
        Version = AgentAssembly.GetName().Version!,
    };

    /// <inheritdoc />
    public ValueTask InitializeAsync(
        ModuleHostInfo host,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(argument: host);
        cancellationToken.ThrowIfCancellationRequested();

        _host = host;
        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    public Task<SduiScreen> RenderAsync(
        ModuleRenderContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(argument: context);
        cancellationToken.ThrowIfCancellationRequested();

        DiagnosticSection[] sections = [BuildDeviceSection(), BuildAgentSection(), BuildRuntimeSection()];
        string report = String.Join(
            separator: "\n\n",
            values: sections.Select(selector: section => section.FormatReport())
        );

        SduiScreen screen = new SduiScreen
        {
            ScreenId = $"node.{_host.NodeId}.{Manifest.Id}",
            Title = Manifest.DisplayName,
            Menu =
            [
                new SduiMenuItem
                {
                    Label = "Copy diagnostic report",
                    Action = new CopyAction { Value = report, Toast = "Diagnostic report copied" },
                },
            ],
            Root = new ColumnNode
            {
                Spacing = 12,
                Children = sections.Select(selector: section => section.BuildCard()).ToArray(),
            },
        };

        return Task.FromResult(result: screen);
    }

    /// <inheritdoc />
    public Task<ModuleActionResult> ExecuteAsync(
        ModuleActionContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(argument: context);
        cancellationToken.ThrowIfCancellationRequested();

        ModuleActionResult result;
        if (String.IsNullOrWhiteSpace(value: context.Command))
            result = ModuleActionResult.InvalidPayload(reason: "A command is required.", fieldName: "command");
        else
            result = ModuleActionResult.UnknownCommand(command: context.Command, moduleId: Manifest.Id);

        return Task.FromResult(result: result);
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
        => ValueTask.CompletedTask;

    private DiagnosticSection BuildDeviceSection()
    {
        OperatingSystemInfo os = _host.OperatingSystem;
        TimeSpan uptime = TimeSpan.FromMilliseconds(milliseconds: Environment.TickCount64);
        DiagnosticSection device = new DiagnosticSection(title: "Device");
        device.AddScreenField(label: "Host", value: _host.HostName, copyable: true);
        device.AddField(label: "OS", value: os.Name, reportValue: os.Platform.ToString());
        device.AddField(label: "OS Version", value: os.Version.ToString());
        device.AddField(label: "OS Architecture", value: os.CpuArchitecture.ToString());
        device.AddField(
            label: "Available CPUs",
            value: Environment.ProcessorCount.ToString(provider: CultureInfo.InvariantCulture)
        );
        device.AddField(label: "System Uptime (awake)", value: FormatUptime(uptime: uptime));
        device.AddField(label: "Local Time", value: FormatTime(time: timeProvider.GetLocalNow()));
        device.AddField(label: "Culture", value: GetCultureName(culture: CultureInfo.CurrentCulture));
        device.AddField(label: "UI Culture", value: GetCultureName(culture: CultureInfo.CurrentUICulture));
        device.AddScreenField(label: "Time Zone", value: timeProvider.LocalTimeZone.Id);
        return device;
    }

    private DiagnosticSection BuildAgentSection()
    {
        TimeSpan uptime = timeProvider.GetElapsedTime(startingTimestamp: _startedAt);
        DiagnosticSection agent = new DiagnosticSection(title: "DockCore Agent");
        agent.AddField(label: "Agent Version", value: _host.AgentVersion.ToString());
        agent.AddField(label: "Build Configuration", value: BuildConfiguration);
        agent.AddField(label: "Commit SHA", value: Commit);
        agent.AddField(label: "SDK Version", value: SdkVersion);
        agent.AddField(label: "SDUI Contract", value: SduiContract.Version.ToString());
        agent.AddField(label: "Agent Uptime", value: FormatUptime(uptime: uptime));
        agent.AddField(label: "Started At", value: FormatTime(time: _startedLocal));
        agent.AddField(label: "Privileges", value: GetPrivileges());
        return agent;
    }

    private static DiagnosticSection BuildRuntimeSection()
    {
        DiagnosticSection runtime = new DiagnosticSection(title: "Runtime");
        runtime.AddField(label: "Framework", value: RuntimeInformation.FrameworkDescription);
        runtime.AddField(label: "Runtime Identifier", value: RuntimeInformation.RuntimeIdentifier);
        runtime.AddField(label: "Process Architecture", value: RuntimeInformation.ProcessArchitecture.ToString());
        runtime.AddField(label: "64-bit Process", value: FormatYesNo(value: Environment.Is64BitProcess));
        runtime.AddField(label: "Server GC", value: FormatYesNo(value: GCSettings.IsServerGC));
        runtime.AddField(label: "GC Latency Mode", value: GCSettings.LatencyMode.ToString());
        runtime.AddField(
            label: "Dynamic Code Supported",
            value: FormatYesNo(value: RuntimeFeature.IsDynamicCodeSupported)
        );
        return runtime;
    }

    private string GetPrivileges()
    {
        if (!_host.OperatingSystem.IsElevated)
            return "Standard";

        if (_host.OperatingSystem.Platform == ModulePlatforms.Windows)
            return "Administrator";

        return "Root";
    }

    private static string GetCommit()
    {
        string? version = AgentAssembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (version is null)
            return "Unknown";

        int separatorIndex = version.LastIndexOf(value: '+', comparisonType: StringComparison.Ordinal);
        if (separatorIndex < 0)
            return "Unknown";

        string sha = version[(separatorIndex + 1)..];
        if (sha.Length is not (40 or 64) || !sha.All(predicate: Char.IsAsciiHexDigit))
            return "Unknown";

        return sha[..12];
    }

    private static string FormatUptime(TimeSpan uptime)
        => uptime.ToString(format: @"d'd 'hh\:mm\:ss", formatProvider: CultureInfo.InvariantCulture);

    private static string FormatTime(DateTimeOffset time)
        => time.ToString(format: "yyyy-MM-dd HH:mm:ss zzz", formatProvider: CultureInfo.InvariantCulture);

    private static string GetCultureName(CultureInfo culture)
    {
        if (culture.Name.Length == 0)
            return "Invariant";

        return culture.Name;
    }

    private static string FormatYesNo(bool value)
    {
        if (value)
            return "Yes";

        return "No";
    }
}
