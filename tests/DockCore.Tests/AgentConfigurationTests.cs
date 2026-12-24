using DockCore.Tests.Infrastructure;
using Microsoft.Extensions.Hosting;

namespace DockCore.Tests;

/// <summary>Проверяет выбор каталога конфигурации агента при запуске.</summary>
public sealed class AgentConfigurationTests
{
    /// <summary>По умолчанию агент читает настройки рядом со сборкой.</summary>
    [Test]
    public async Task CreateBuilder_ShouldLoadSettingsFromApplicationDirectory()
    {
        string directory = Path.Combine(
            path1: RepositorySourceFiles.FindRepositoryRoot(),
            path2: DockCoreProjects.AgentRootDirectory,
            path3: DockCoreProjects.AgentAssemblyName);
        HostApplicationBuilder builder = Agent.Program.CreateBuilder(args: [], applicationDirectory: directory);
        using IHost host = builder.Build();

        await Assert.That(value: builder.Environment.ContentRootPath).IsEqualTo(expected: directory);
        await Assert.That(value: builder.Configuration["AgentHub:Url"])
            .IsEqualTo(expected: "http://localhost:5000/hubs/agent");
    }

    /// <summary>Явный каталог и адрес хаба из командной строки имеют приоритет.</summary>
    [Test]
    public async Task CreateBuilder_ShouldRespectExplicitContentRootAndHubUrl()
    {
        string root = RepositorySourceFiles.FindRepositoryRoot();
        const string Url = "http://localhost:5051/hubs/agent";
        HostApplicationBuilder builder = Agent.Program.CreateBuilder(
            args: ["--contentRoot", root, "--AgentHub:Url", Url],
            applicationDirectory: AppContext.BaseDirectory);
        using IHost host = builder.Build();

        await Assert.That(value: builder.Environment.ContentRootPath).IsEqualTo(expected: root);
        await Assert.That(value: builder.Configuration["AgentHub:Url"]).IsEqualTo(expected: Url);
    }
}
