using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace DockCore.Json.Generator.Analysis;

/// <summary>Проверяет исключение декларативных методов Configure из покрытия кода.</summary>
[DiagnosticAnalyzer(firstLanguage: LanguageNames.CSharp)]
public sealed class JsonCoverageAnalyzer : DiagnosticAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics
        => [JsonDiagnostics.MissingCoverageExclusion];

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(analysisMode: GeneratedCodeAnalysisFlags.None);
        context.RegisterSymbolAction(action: Analyze, symbolKinds: [SymbolKind.Method]);
    }

    private static void Analyze(SymbolAnalysisContext context)
    {
        IMethodSymbol method = (IMethodSymbol)context.Symbol;
        if (JsonContractAnalyzer.GetConfigurationKind(method: method, compilation: context.Compilation) is null)
            return;

        INamedTypeSymbol? exclusion = context.Compilation.GetTypeByMetadataName(
            fullyQualifiedMetadataName: "System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverageAttribute"
        );
        if (exclusion is null || method.GetAttributes().Any(
            predicate: attribute => SymbolEqualityComparer.Default.Equals(x: attribute.AttributeClass, y: exclusion)))
            return;

        context.ReportDiagnostic(diagnostic: Diagnostic.Create(
            descriptor: JsonDiagnostics.MissingCoverageExclusion,
            location: method.Locations[0]
        ));
    }
}
