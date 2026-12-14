using System.Reflection;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using DockCore.Sdk.Modules.Results;
using DockCore.Sdk.Modules.Routing;
using DockCore.Sdk.Sdui.Actions;
using DockCore.Sdk.Sdui.Attributes;
using DockCore.Sdk.Sdui.Nodes;
using DockCore.Sdk.Sdui.Serialization;
using DockCore.Tests.Infrastructure;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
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
            .ShouldNot().HaveDependencyOnAny(dependencies:
            [
                DockCoreProjects.SharedAssemblyName,
                DockCoreProjects.ApiAssemblyName,
                DockCoreProjects.AgentAssemblyName,
            ]).GetResult();

        await Assert.That(value: result.IsSuccessful).IsTrue();
    }

    [Test]
    public async Task Shared_ShouldNotDependOn_ApiOrAgent()
    {
        ArchTestResult result = Types.InAssembly(assembly: DockCoreProjects.SharedAssembly)
            .ShouldNot().HaveDependencyOnAny(dependencies: [
                DockCoreProjects.ApiAssemblyName,
                DockCoreProjects.AgentAssemblyName,
            ]).GetResult();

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
    public async Task UiNodeSubtypes_ShouldFollowSduiConventions()
        => await AssertValidSduiHierarchyAsync<UiNode, SduiNodeAttribute>();

    [Test]
    public async Task SduiActionSubtypes_ShouldFollowSduiConventions()
        => await AssertValidSduiHierarchyAsync<SduiAction, SduiActionAttribute>();

    [Test]
    public async Task ModuleRouteAndActionResultSubtypes_ShouldBeSealed()
    {
        ArchTestResult routeResult = Types.InAssembly(assembly: DockCoreProjects.SdkAssembly)
            .That().Inherit(type: typeof(ModuleRoute))
            .And().AreNotAbstract()
            .Should().BeSealed()
            .GetResult();
        await Assert.That(value: routeResult.IsSuccessful).IsTrue();

        ArchTestResult actionResult = Types.InAssembly(assembly: DockCoreProjects.SdkAssembly)
            .That().Inherit(type: typeof(ModuleActionResult))
            .And().AreNotAbstract()
            .Should().BeSealed()
            .GetResult();
        await Assert.That(value: actionResult.IsSuccessful).IsTrue();
    }

    [Test]
    public async Task Sdk_ShouldNotHaveExternalNuGetDependencies()
    {
        AssemblyName[] referenced = DockCoreProjects.SdkAssembly.GetReferencedAssemblies();

        foreach (AssemblyName reference in referenced)
        {
            string name = reference.Name ?? String.Empty;
            bool isStandardBcl =
                name.StartsWith(value: "System.", comparisonType: StringComparison.Ordinal) ||
                String.Equals(a: name, b: "System", comparisonType: StringComparison.Ordinal) ||
                String.Equals(a: name, b: "netstandard", comparisonType: StringComparison.Ordinal) ||
                String.Equals(a: name, b: "mscorlib", comparisonType: StringComparison.Ordinal);

            await Assert.That(value: isStandardBcl).IsTrue()
                .Because(message: $"DockCore.Sdk must not reference external assembly '{name}'.");
        }

        string sdkCsprojPath = Path.Combine(
            path1: RepositorySourceFiles.FindRepositoryRoot(),
            path2: "sdk",
            path3: "DockCore.Sdk",
            path4: "DockCore.Sdk.csproj"
        );
        string sdkCsproj = await File.ReadAllTextAsync(path: sdkCsprojPath);
        await Assert.That(value: sdkCsproj).DoesNotContain(expected: "<PackageReference");
        await Assert.That(value: sdkCsproj).DoesNotContain(expected: "<ProjectReference");
    }

    [Test]
    public async Task ClosedModuleHierarchies_ShouldNotBeExtensibleFromExternalAssembly()
    {
        string source =
            "using DockCore.Sdk.Modules.Enums;\n" +
            "using DockCore.Sdk.Modules.Results;\n" +
            "using DockCore.Sdk.Modules.Routing;\n" +
            "namespace ExternalPlugin;\n" +
            "public sealed class ExternalActionResult : ModuleActionResult { }\n" +
            "public sealed class ExternalFailedResult : ModuleActionFailedResult\n" +
            "{\n" +
            "    public override ModuleErrorCode ErrorCode => ModuleErrorCode.ExecutionFailed;\n" +
            "    public override string Message => \"external\";\n" +
            "}\n" +
            "public sealed class ExternalRoute : ModuleRoute\n" +
            "{\n" +
            "    public ExternalRoute() : base(ModuleRoute.Main.Query) { }\n" +
            "}\n";

        SyntaxTree syntaxTree = CSharpSyntaxTree.ParseText(text: source);
        MetadataReference[] references = CreateExternalCompilationReferences();
        CSharpCompilation compilation = CSharpCompilation.Create(
            assemblyName: "ExternalPlugin",
            syntaxTrees: [syntaxTree],
            references: references,
            options: new CSharpCompilationOptions(outputKind: OutputKind.DynamicallyLinkedLibrary)
        );

        Diagnostic[] inaccessibleCtorErrors = compilation
            .GetDiagnostics()
            .Where(predicate: d =>
                d.Severity == DiagnosticSeverity.Error &&
                String.Equals(a: d.Id, b: "CS0122", comparisonType: StringComparison.Ordinal)
            )
            .ToArray();

        await Assert.That(value: inaccessibleCtorErrors).Count().IsEqualTo(expected: 3);
    }

    private static MetadataReference[] CreateExternalCompilationReferences()
    {
        string? trustedAssemblies = AppContext.GetData(name: "TRUSTED_PLATFORM_ASSEMBLIES") as string;
        if (String.IsNullOrWhiteSpace(value: trustedAssemblies))
        {
            throw new InvalidOperationException(
                message: "TRUSTED_PLATFORM_ASSEMBLIES metadata is required for Roslyn compilation tests."
            );
        }

        return trustedAssemblies
            .Split(separator: Path.PathSeparator, options: StringSplitOptions.RemoveEmptyEntries)
            .Select(selector: path => MetadataReference.CreateFromFile(path: path))
            .Cast<MetadataReference>()
            .ToArray();
    }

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
