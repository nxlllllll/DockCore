using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using DockCore.Sdk.Sdui.Actions;
using DockCore.Sdk.Sdui.Attributes;
using DockCore.Sdk.Sdui.Nodes;
using DockCore.Sdk.Sdui.Serialization;
using DockCore.Tests.Infrastructure;
using NetArchTest.Rules;
using ArchTestResult = NetArchTest.Rules.TestResult;

namespace DockCore.Tests;

/// <summary>Проверяет архитектурные границы и правила SDUI в сборках DockCore.</summary>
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

    [Test]
    public async Task UiNodeSubtypes_ShouldFollowSduiConventions() =>
        await AssertValidSduiHierarchyAsync<UiNode, SduiNodeAttribute>();

    [Test]
    public async Task SduiActionSubtypes_ShouldFollowSduiConventions() =>
        await AssertValidSduiHierarchyAsync<SduiAction, SduiActionAttribute>();

    private static async Task AssertValidSduiHierarchyAsync<TBase, TAttribute>()
        where TAttribute : SduiTypeAttribute
    {
        ArchTestResult result = Types.InAssembly(assembly: DockCoreProjects.SdkAssembly)
            .That().Inherit(type: typeof(TBase))
            .And().AreNotAbstract()
            .Should().BeSealed()
            .And().HaveCustomAttribute(attribute: typeof(TAttribute))
            .GetResult();

        await Assert.That(value: result.IsSuccessful).IsTrue();

        bool baseHasJsonDerivedType = Attribute.IsDefined(
            element: typeof(TBase),
            attributeType: typeof(JsonDerivedTypeAttribute),
            inherit: false
        );
        await Assert.That(value: baseHasJsonDerivedType).IsFalse();

        IReadOnlyList<JsonDerivedType> derivedTypes = SduiJsonConfigurator.ResolveDerivedTypes<TBase, TAttribute>();
        await Assert.That(value: derivedTypes).IsNotEmpty();
    }
}
