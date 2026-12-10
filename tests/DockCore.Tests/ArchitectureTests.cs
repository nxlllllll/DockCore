using DockCore.Sdk;
using DockCore.Shared;
using NetArchTest.Rules;
using ArchTestResult = NetArchTest.Rules.TestResult;
using ReflectionAssembly = System.Reflection.Assembly;

namespace DockCore.Tests;

public sealed class ArchitectureTests
{
    private const string Shared = "DockCore.Shared";
    private const string Api = "DockCore.ControlPlane.Api";
    private const string Agent = "DockCore.Agent";

    private static readonly ReflectionAssembly SdkAssembly = typeof(SduiContract).Assembly;
    private static readonly ReflectionAssembly SharedAssembly = typeof(HostApplicationBuilderExtensions).Assembly;
    private static readonly ReflectionAssembly ApiAssembly = ReflectionAssembly.Load(assemblyString: Api);
    private static readonly ReflectionAssembly AgentAssembly = ReflectionAssembly.Load(assemblyString: Agent);

    [Test]
    public async Task Sdk_ShouldNotDependOn_SharedApiOrAgent()
    {
        ArchTestResult result = Types.InAssembly(assembly: SdkAssembly)
            .ShouldNot().HaveDependencyOnAny(Shared, Api, Agent)
            .GetResult();

        await Assert.That(value: result.IsSuccessful).IsTrue();
    }

    [Test]
    public async Task Shared_ShouldNotDependOn_ApiOrAgent()
    {
        ArchTestResult result = Types.InAssembly(assembly: SharedAssembly)
            .ShouldNot().HaveDependencyOnAny(Api, Agent)
            .GetResult();

        await Assert.That(value: result.IsSuccessful).IsTrue();
    }

    [Test]
    public async Task Api_ShouldNotDependOn_Agent()
    {
        ArchTestResult result = Types.InAssembly(assembly: ApiAssembly)
            .ShouldNot().HaveDependencyOn(dependency: Agent)
            .GetResult();

        await Assert.That(value: result.IsSuccessful).IsTrue();
    }

    [Test]
    public async Task Agent_ShouldNotDependOn_Api()
    {
        ArchTestResult result = Types.InAssembly(assembly: AgentAssembly)
            .ShouldNot().HaveDependencyOn(dependency: Api)
            .GetResult();

        await Assert.That(value: result.IsSuccessful).IsTrue();
    }
}
