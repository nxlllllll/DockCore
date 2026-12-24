using System.Globalization;
using System.Reflection;
using System.Runtime;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DockCore.Sdk;
using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Modules;
using DockCore.Sdk.Modules.Enums;
using DockCore.Sdk.Modules.Models;
using DockCore.Sdk.Modules.Results;
using DockCore.Sdk.Sdui.Models;
using DockCore.Sdk.Sdui.Nodes;

namespace DockCore.Agent.Modules;

/// <summary>Показывает сведения об устройстве, агенте и среде выполнения.</summary>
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
        Id = new ModuleId(Value: "core.diagnostics"),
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

        SduiScreen screen = new SduiScreen
        {
            ScreenId = $"node.{_host.NodeId}.{Manifest.Id}",
            Title = Manifest.DisplayName,
            Root = new ColumnNode
            {
                Spacing = 12,
                Children = [BuildDeviceCard(), BuildAgentCard(), BuildRuntimeCard()],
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

    private CardNode BuildDeviceCard()
    {
        OperatingSystemInfo os = _host.OperatingSystem;
        TimeSpan uptime = TimeSpan.FromMilliseconds(milliseconds: Environment.TickCount64);
        return new CardNode
        {
            Title = "Device",
            Children =
            [
                CreateRow(label: "Host", value: _host.HostName),
                CreateRow(label: "OS", value: os.Name),
                CreateRow(label: "OS Version", value: os.Version.ToString()),
                CreateRow(label: "OS Architecture", value: os.CpuArchitecture.ToString()),
                CreateRow(
                    label: "Available CPUs",
                    value: Environment.ProcessorCount.ToString(provider: CultureInfo.InvariantCulture)
                ),
                CreateRow(label: "System Uptime (awake)", value: FormatUptime(uptime: uptime)),
                CreateRow(label: "Local Time", value: FormatTime(time: timeProvider.GetLocalNow())),
                CreateRow(label: "Culture", value: GetCultureName(culture: CultureInfo.CurrentCulture)),
                CreateRow(label: "UI Culture", value: GetCultureName(culture: CultureInfo.CurrentUICulture)),
                CreateRow(label: "Time Zone", value: timeProvider.LocalTimeZone.Id),
            ],
        };
    }

    private CardNode BuildAgentCard()
    {
        TimeSpan uptime = timeProvider.GetElapsedTime(startingTimestamp: _startedAt);
        return new CardNode
        {
            Title = "DockCore Agent",
            Children =
            [
                CreateRow(label: "Agent Version", value: _host.AgentVersion.ToString()),
                CreateRow(label: "Build Configuration", value: BuildConfiguration),
                CreateRow(label: "Commit SHA", value: Commit),
                CreateRow(label: "SDK Version", value: SdkVersion),
                CreateRow(label: "SDUI Contract", value: SduiContract.Version.ToString()),
                CreateRow(label: "Agent Uptime", value: FormatUptime(uptime: uptime)),
                CreateRow(label: "Started At", value: FormatTime(time: _startedLocal)),
                CreateRow(label: "Privileges", value: GetPrivileges()),
            ],
        };
    }

    private static CardNode BuildRuntimeCard() => new CardNode
    {
        Title = "Runtime",
        Children =
        [
            CreateRow(label: "Framework", value: RuntimeInformation.FrameworkDescription),
            CreateRow(label: "Runtime Identifier", value: RuntimeInformation.RuntimeIdentifier),
            CreateRow(label: "Process Architecture", value: RuntimeInformation.ProcessArchitecture.ToString()),
            CreateRow(label: "64-bit Process", value: FormatYesNo(value: Environment.Is64BitProcess)),
            CreateRow(label: "Server GC", value: FormatYesNo(value: GCSettings.IsServerGC)),
            CreateRow(label: "GC Latency Mode", value: GCSettings.LatencyMode.ToString()),
            CreateRow(
                label: "Dynamic Code Supported",
                value: FormatYesNo(value: RuntimeFeature.IsDynamicCodeSupported)
            ),
        ],
    };

    private static KeyValueNode CreateRow(
        string label,
        string value
    ) => new KeyValueNode { Label = label, Value = value };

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
