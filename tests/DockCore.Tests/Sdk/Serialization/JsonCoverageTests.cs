using System.Collections.Immutable;
using DockCore.Json.CodeFixes;
using DockCore.Json.Generator.Analysis;
using DockCore.Tests.Infrastructure;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.Diagnostics;

namespace DockCore.Tests.Sdk.Serialization;

/// <summary>Проверяет диагностику и исправление атрибута на описании JSON.</summary>
public sealed class JsonCoverageTests
{
    /// <summary>Диагностика указывает на имя метода каждого вида JSON-описаний.</summary>
    [Test]
    [Arguments(values: ["JsonContract"])]
    [Arguments(values: ["JsonFragment"])]
    [Arguments(values: ["JsonContractExtension"])]
    public async Task Configure_ShouldRequireMethodAttribute(string definition)
    {
        string source = $$"""
            using DockCore.Sdk.Serialization;

            sealed class ExcludeFromCodeCoverageAttribute : System.Attribute { }

            [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
            sealed class Contract : {{definition}}<object>
            {
                [ExcludeFromCodeCoverage]
                protected override JsonDefinition Configure(JsonBuilder builder) => throw new System.Exception();
            }
            """;
        Compilation compilation = ExternalCompilation.Create(source: source);
        await Assert.That(value: compilation.GetDiagnostics()).IsEmpty();
        Diagnostic warning = (await AnalyzeAsync(compilation: compilation)).Single();
        await Assert.That(value: warning.Id).IsEqualTo(expected: "DCJSON020");
        await Assert.That(value: warning.Severity).IsEqualTo(expected: DiagnosticSeverity.Warning);
        await Assert.That(value: source[warning.Location.SourceSpan.Start..warning.Location.SourceSpan.End])
            .IsEqualTo(expected: "Configure");
    }

    /// <summary>Псевдоним атрибута допустим, одноимённые посторонние методы игнорируются.</summary>
    [Test]
    public async Task Configure_ShouldRecognizeAttributeAliasAndIgnoreUnrelatedOverrides()
    {
        const string source = """
            using DockCore.Sdk.Serialization;
            using Skip = System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverageAttribute;

            sealed class Contract : JsonContract<object>
            {
                [Skip]
                protected override JsonDefinition Configure(JsonBuilder builder) => throw new System.Exception();
            }
            abstract class Parent { public abstract void Configure(); }
            sealed class Child : Parent { public override void Configure() { } }
            """;
        Compilation compilation = ExternalCompilation.Create(source: source);
        await Assert.That(value: compilation.GetDiagnostics()).IsEmpty();
        await Assert.That(value: await AnalyzeAsync(compilation: compilation)).IsEmpty();
    }

    /// <summary>Исправление сохраняет комментарий, атрибуты, тело и метод фабрики.</summary>
    [Test]
    public async Task CodeFix_ShouldExcludeOnlyConfigure()
    {
        const string source = """
            using DockCore.Sdk.Serialization;

            sealed class Contract : JsonContract<object>
            {
                // Contract definition
                [System.Diagnostics.DebuggerHidden]
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Create(factory: CreateItem);

                private static object CreateItem() => new object();
            }
            """;
        using AdhocWorkspace workspace = new AdhocWorkspace();
        Compilation template = ExternalCompilation.Create(source: source);
        Project project = workspace.AddProject(name: "Contracts", language: LanguageNames.CSharp)
            .WithCompilationOptions(options: template.Options)
            .AddMetadataReferences(metadataReferences: template.References);
        Document document = project.AddDocument(name: "Contract.cs", text: source);
        Compilation original = (await document.Project.GetCompilationAsync())!;
        Diagnostic diagnostic = (await AnalyzeAsync(compilation: original)).Single();
        JsonCoverageCodeFixProvider provider = new JsonCoverageCodeFixProvider();
        List<CodeAction> actions = [];
        await provider.RegisterCodeFixesAsync(context: new CodeFixContext(
            document: document,
            diagnostic: diagnostic,
            registerCodeFix: (action, _) => actions.Add(item: action),
            cancellationToken: CancellationToken.None
        ));

        ImmutableArray<CodeActionOperation> operations = await actions.Single()
            .GetOperationsAsync(cancellationToken: CancellationToken.None);
        Solution solution = operations.OfType<ApplyChangesOperation>().Single().ChangedSolution;
        Document updated = solution.GetDocument(documentId: document.Id)!;
        Compilation fixedCompilation = (await updated.Project.GetCompilationAsync())!;
        await Assert.That(value: fixedCompilation.GetDiagnostics()).IsEmpty();
        await Assert.That(value: await AnalyzeAsync(compilation: fixedCompilation)).IsEmpty();
        string text = (await updated.GetTextAsync()).ToString();
        await Assert.That(value: text).Contains(expected: "// Contract definition");
        await Assert.That(value: text).Contains(expected: "[System.Diagnostics.DebuggerHidden]");
        await Assert.That(value: text).Contains(expected: "=> builder.Create(factory: CreateItem);");
        INamedTypeSymbol contract = fixedCompilation.GetTypeByMetadataName(fullyQualifiedMetadataName: "Contract")!;
        await Assert.That(value: contract.GetMembers(name: "CreateItem").Single().GetAttributes()).IsEmpty();
    }

    private static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(Compilation compilation)
        => await compilation.WithAnalyzers(analyzers: [new JsonCoverageAnalyzer()]).GetAnalyzerDiagnosticsAsync();
}
