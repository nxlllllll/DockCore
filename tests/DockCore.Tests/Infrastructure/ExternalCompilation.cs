using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace DockCore.Tests.Infrastructure;

/// <summary>Проверяет доступность и типизацию API из отдельной сборки потребителя.</summary>
internal static class ExternalCompilation
{
    private static readonly CSharpCompilation Template = CSharpCompilation.Create(
        assemblyName: "ExternalPlugin",
        references: CreateReferences(),
        options: new CSharpCompilationOptions(outputKind: OutputKind.DynamicallyLinkedLibrary)
    );

    internal static CSharpCompilation Create(string source)
        => Template.AddSyntaxTrees(trees: [CSharpSyntaxTree.ParseText(text: source)]);

    internal static ImmutableArray<Diagnostic> GetDiagnostics(string source)
        => Create(source: source).GetDiagnostics();

    private static IEnumerable<MetadataReference> CreateReferences()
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
            .Select(selector: path => MetadataReference.CreateFromFile(path: path));
    }
}
