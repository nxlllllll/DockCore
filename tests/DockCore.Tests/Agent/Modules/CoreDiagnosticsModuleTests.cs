using System.Runtime.InteropServices;
using System.Text.Json;
using DockCore.Agent.Modules;
using DockCore.Sdk.Modules.Enums;
using DockCore.Sdk.Modules.Errors;
using DockCore.Sdk.Modules.Models;
using DockCore.Sdk.Modules.Results;
using DockCore.Sdk.Sdui.Models;
using DockCore.Sdk.Sdui.Nodes;
using DockCore.Sdk.Serialization;
using DockCore.Tests.Fixtures.Common;
using DockCore.Tests.Infrastructure;
using Microsoft.Extensions.Time.Testing;

namespace DockCore.Tests.Agent.Modules;

/// <summary>Проверяет информационный экран встроенного модуля диагностики.</summary>
public sealed class CoreDiagnosticsModuleTests
{
    private static readonly ModuleHostInfo Host = new ModuleHostInfo
    {
        NodeId = TestNode.Home,
        HostName = "HOME-PC",
        AgentVersion = new Version(major: 1, minor: 2, build: 3, revision: 0),
        OperatingSystem = new OperatingSystemInfo
        {
            Name = "Windows 11 Pro 24H2",
            Platform = ModulePlatforms.Windows,
            Version = new Version(major: 10, minor: 0, build: 26100, revision: 0),
            CpuArchitecture = Architecture.X64,
        },
    };

    /// <summary>Сверяет экран устройства без команд с эталонным JSON контракта.</summary>
    [Test]
    public async Task Render_ShouldMatchReadOnlyDiagnosticsScreen()
    {
        FakeTimeProvider clock = new FakeTimeProvider(startDateTime: DateTimeOffset.UnixEpoch);
        await using CoreDiagnosticsModule module = new CoreDiagnosticsModule(timeProvider: clock);
        await module.InitializeAsync(host: Host, cancellationToken: CancellationToken.None);
        ModuleRenderContext context = new ModuleRenderContext { NodeId = Host.NodeId };
        clock.Advance(delta: new TimeSpan(days: 1, hours: 2, minutes: 3, seconds: 4));

        SduiScreen screen = await module.RenderAsync(context: context, cancellationToken: CancellationToken.None);
        await Assert.That(value: screen.Menu).IsNull();
        await Assert.That(value: screen.BottomActions).IsNull();
        await Assert.That(value: screen.ScreenId).IsEqualTo(expected: $"node.{TestNode.Id}.core.diagnostics");

        string path = Path.Combine(
            paths: [RepositorySourceFiles.FindRepositoryRoot(), "contracts", "sdui", "v1", "diagnostics-screen.json"]
        );
        SduiScreen expected = JsonSerializer.Deserialize<SduiScreen>(
            json: await File.ReadAllTextAsync(path: path),
            options: DockCoreJsonConfigurator.CreateOptions()
        )!;
        await Assert.That(value: screen.Title).IsEqualTo(expected: expected.Title);
        await Assert.That(value: expected.Menu).IsNull();
        await Assert.That(value: expected.BottomActions).IsNull();
        ColumnNode root = (ColumnNode)screen.Root;
        ColumnNode sample = (ColumnNode)expected.Root;
        await Assert.That(value: root.Children.Count).IsEqualTo(expected: sample.Children.Count);
        for (int index = 0; index < sample.Children.Count; index++)
        {
            CardNode card = (CardNode)root.Children[index];
            CardNode template = (CardNode)sample.Children[index];
            await Assert.That(value: card.Menu).IsNull();
            await Assert.That(value: card.Action).IsNull();
            await Assert.That(value: card.Children.Cast<KeyValueNode>().Any(predicate: row => row.Copyable)).IsFalse();
            await Assert.That(value: card.Title).IsEqualTo(expected: template.Title);
            await Assert.That(value: card.Children.Cast<KeyValueNode>().Select(selector: row => row.Label))
                .IsEquivalentTo(expected: template.Children.Cast<KeyValueNode>().Select(selector: row => row.Label));
        }

        Dictionary<string, string> fields = ReadFields(root: root);
        await Assert.That(value: fields["Host"]).IsEqualTo(expected: Host.HostName);
        await Assert.That(value: fields["OS"]).IsEqualTo(expected: Host.OperatingSystem.Name);
        await Assert.That(value: fields["OS Version"]).IsEqualTo(expected: "10.0.26100.0");
        await Assert.That(value: fields["Time Zone"]).IsEqualTo(expected: "UTC");
        await Assert.That(value: fields["Local Time"]).IsEqualTo(expected: "1970-01-02 02:03:04 +00:00");
        await Assert.That(value: fields["Agent Version"]).IsEqualTo(expected: "1.2.3.0");
        await Assert.That(value: fields["SDK Version"])
            .IsEqualTo(expected: DockCoreProjects.SdkAssembly.GetName().Version!.ToString());
        await Assert.That(value: fields["SDUI Contract"]).IsEqualTo(expected: screen.ContractVersion.ToString());
        await Assert.That(value: module.Manifest.Version)
            .IsEqualTo(expected: DockCoreProjects.AgentAssembly.GetName().Version!);
        await Assert.That(value: fields["Started At"]).IsEqualTo(expected: "1970-01-01 00:00:00 +00:00");
        await Assert.That(value: fields["Agent Uptime"]).IsEqualTo(expected: "1d 02:03:04");
        await Assert.That(value: fields["Privileges"]).IsEqualTo(expected: "Standard");
        await Assert.That(value: fields["Framework"]).IsEqualTo(expected: RuntimeInformation.FrameworkDescription);
        await Assert.That(value: fields["Runtime Identifier"])
            .IsEqualTo(expected: RuntimeInformation.RuntimeIdentifier);
    }

    /// <summary>Проверяет отображение прав администратора Windows.</summary>
    [Test]
    public async Task Render_ShouldShowAdministratorForElevatedWindowsProcess()
    {
        await using CoreDiagnosticsModule module = new CoreDiagnosticsModule(timeProvider: TimeProvider.System);
        ModuleHostInfo host = Host with { OperatingSystem = Host.OperatingSystem with { IsElevated = true } };
        await module.InitializeAsync(host: host, cancellationToken: CancellationToken.None);
        ModuleRenderContext context = new ModuleRenderContext { NodeId = host.NodeId };

        SduiScreen screen = await module.RenderAsync(context: context, cancellationToken: CancellationToken.None);
        Dictionary<string, string> fields = ReadFields(root: (ColumnNode)screen.Root);
        await Assert.That(value: fields["Privileges"]).IsEqualTo(expected: "Administrator");
    }

    /// <summary>Модуль только отображает данные и отклоняет команды.</summary>
    [Test]
    public async Task Execute_ShouldRejectCommands()
    {
        await using CoreDiagnosticsModule module = new CoreDiagnosticsModule(timeProvider: TimeProvider.System);
        await module.InitializeAsync(host: Host, cancellationToken: CancellationToken.None);
        ModuleActionContext context = new ModuleActionContext { NodeId = Host.NodeId, Command = "core.unknown" };

        ModuleActionResult result = await module.ExecuteAsync(
            context: context,
            cancellationToken: CancellationToken.None
        );
        await Assert.That(value: result).IsTypeOf<ModuleActionFailedResult>();
        await Assert.That(value: ((ModuleActionFailedResult)result).Error).IsEqualTo(expected: new UnknownCommandError
        {
            Command = context.Command,
            ModuleId = module.Manifest.Id
        });

        ModuleActionResult invalid = await module.ExecuteAsync(
            context: context with { Command = " " },
            cancellationToken: CancellationToken.None
        );
        await Assert.That(value: invalid).IsTypeOf<ModuleActionFailedResult>();
        await Assert.That(value: ((ModuleActionFailedResult)invalid).Error).IsEqualTo(expected: new InvalidPayloadError
        {
            FieldName = "command",
            Reason = "A command is required."
        });
        await Assert.ThrowsAsync<OperationCanceledException>(action: async () =>
            await module.ExecuteAsync(context: context, cancellationToken: new CancellationToken(canceled: true))
        );
    }

    private static Dictionary<string, string> ReadFields(ColumnNode root)
        => root.Children.Cast<CardNode>()
            .SelectMany(selector: card => card.Children)
            .Cast<KeyValueNode>()
            .ToDictionary(
                keySelector: row => row.Label,
                elementSelector: row => row.Value,
                comparer: StringComparer.Ordinal
            );
}
