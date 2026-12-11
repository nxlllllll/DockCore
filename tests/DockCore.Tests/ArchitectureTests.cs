using DockCore.Tests.Infrastructure;
using NetArchTest.Rules;
using ArchTestResult = NetArchTest.Rules.TestResult;

namespace DockCore.Tests;

/// <summary>
/// Проверяет архитектурные границы и допустимые зависимости между сборками DockCore.
/// </summary>
public sealed class ArchitectureTests
{
    [Test]
    public async Task Sdk_ShouldNotDependOn_SharedApiOrAgent()
    {
        ArchTestResult result = Types.InAssembly(assembly: DockCoreProjects.SdkAssembly)
            .ShouldNot().HaveDependencyOnAny(
                DockCoreProjects.SharedAssemblyName,
                DockCoreProjects.ApiAssemblyName,
                DockCoreProjects.AgentAssemblyName
            ).GetResult();

        await Assert.That(value: result.IsSuccessful).IsTrue();
    }

    [Test]
    public async Task Shared_ShouldNotDependOn_ApiOrAgent()
    {
        ArchTestResult result = Types.InAssembly(assembly: DockCoreProjects.SharedAssembly)
            .ShouldNot().HaveDependencyOnAny(
                DockCoreProjects.ApiAssemblyName,
                DockCoreProjects.AgentAssemblyName
            ).GetResult();

        await Assert.That(value: result.IsSuccessful).IsTrue();
    }

    [Test]
    public async Task Api_ShouldNotDependOn_Agent()
    {
        ArchTestResult result = Types.InAssembly(assembly: DockCoreProjects.ApiAssembly)
            .ShouldNot().HaveDependencyOn(dependency: DockCoreProjects.AgentAssemblyName)
            .GetResult();

        await Assert.That(value: result.IsSuccessful).IsTrue();
    }

    [Test]
    public async Task Agent_ShouldNotDependOn_Api()
    {
        ArchTestResult result = Types.InAssembly(assembly: DockCoreProjects.AgentAssembly)
            .ShouldNot().HaveDependencyOn(dependency: DockCoreProjects.ApiAssemblyName)
            .GetResult();

        await Assert.That(value: result.IsSuccessful).IsTrue();
    }
}
