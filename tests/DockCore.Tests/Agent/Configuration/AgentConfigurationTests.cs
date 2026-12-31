using DockCore.Agent.Authentication;
using DockCore.Agent.Modules;
using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Modules;
using DockCore.Sdk.Modules.Models;
using DockCore.Shared;
using DockCore.Tests.Fixtures.Common;
using DockCore.Tests.Fixtures.Modules;
using DockCore.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DockCore.Tests.Agent.Configuration;

/// <summary>Проверяет загрузку конфигурации и токена агента при запуске.</summary>
public sealed class AgentConfigurationTests
{
    /// <summary>При отсутствии или повреждении токена агент не подставляет имя машины.</summary>
    [Test]
    [Arguments(values: null)]
    [Arguments(values: "")]
    [Arguments(values: "invalid-token")]
    public async Task InvalidCredentials_ShouldFailBeforeModuleStartup(string? value)
    {
        await using DispatchTestModule module = new DispatchTestModule(id: new ModuleId(Value: "test.module"));
        HostApplicationBuilder builder = CreateAgentBuilder(token: value);
        builder.Services.AddSingleton<IDockModule>(implementationInstance: module);
        using IHost host = builder.Build();

        InvalidOperationException? error = await Assert.ThrowsAsync<InvalidOperationException>(
            action: async () => await host.StartAsync(cancellationToken: CancellationToken.None));

        await Assert.That(value: error!.Message).IsEqualTo(expected: "Missing or invalid AgentHub:Token.");
        await Assert.That(value: module.Host).IsNull();
    }

    /// <summary>Изменение настроек не подменяет токен уже запущенного узла.</summary>
    [Test]
    public async Task Credentials_ShouldKeepModuleIdentityUntilRestart()
    {
        HostApplicationBuilder builder = CreateAgentBuilder(token: TestNode.Token);
        using IHost host = builder.Build();
        await host.StartAsync(cancellationToken: CancellationToken.None);
        ModuleHostInfo info = host.Services.GetRequiredService<ModuleHostInfo>();
        builder.Configuration["AgentHub:Token"] = TestNode.Token.Replace(
            oldValue: TestNode.Id, newValue: TestNode.OtherId, comparisonType: StringComparison.Ordinal);

        INodeCredentialsProvider credentials = host.Services.GetRequiredService<INodeCredentialsProvider>();
        await Assert.That(value: credentials.NodeId).IsSameReferenceAs(expected: info.NodeId);
        await Assert.That(value: await credentials.GetAccessTokenAsync()).IsEqualTo(expected: TestNode.Token);
        await host.StopAsync(cancellationToken: CancellationToken.None);
    }

    /// <summary>По умолчанию агент читает настройки рядом со сборкой.</summary>
    [Test]
    public async Task CreateBuilder_ShouldLoadSettingsFromApplicationDirectory()
    {
        string directory = Path.Combine(
            path1: RepositorySourceFiles.FindRepositoryRoot(),
            path2: DockCoreProjects.AgentRootDirectory,
            path3: DockCoreProjects.AgentAssemblyName);
        HostApplicationBuilder builder = DockCore.Agent.Program.CreateBuilder(args: [], applicationDirectory: directory);
        using IHost host = builder.Build();

        await Assert.That(value: builder.Environment.ContentRootPath).IsEqualTo(expected: directory);
        await Assert.That(value: builder.Configuration["AgentHub:Url"])
            .IsEqualTo(expected: "https://localhost:5001/hubs/agent");
    }

    /// <summary>Явный каталог и адрес хаба из командной строки имеют приоритет.</summary>
    [Test]
    public async Task CreateBuilder_ShouldRespectExplicitContentRootAndHubUrl()
    {
        string root = RepositorySourceFiles.FindRepositoryRoot();
        const string Url = "https://localhost:5051/hubs/agent";
        HostApplicationBuilder builder = DockCore.Agent.Program.CreateBuilder(
            args: ["--contentRoot", root, "--AgentHub:Url", Url],
            applicationDirectory: AppContext.BaseDirectory);
        using IHost host = builder.Build();

        await Assert.That(value: builder.Environment.ContentRootPath).IsEqualTo(expected: root);
        await Assert.That(value: builder.Configuration["AgentHub:Url"]).IsEqualTo(expected: Url);
    }

    private static HostApplicationBuilder CreateAgentBuilder(string? token)
    {
        HostApplicationBuilder builder = Host.CreateApplicationBuilder();
        builder.AddDockCoreDefaults();
        builder.Logging.ClearProviders();
        builder.Configuration["AgentHub:Token"] = token;
        builder.Services.AddNodeCredentials();
        builder.Services.AddDockCoreModules();
        return builder;
    }
}
