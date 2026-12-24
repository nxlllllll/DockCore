using DockCore.Json.Generator.Analysis;
using DockCore.Json.Generator.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace DockCore.Json.Generator;

/// <summary>Проверяет Configure и создаёт конвертеры для partial-контрактов.</summary>
[Generator]
public sealed class JsonContractGenerator : IIncrementalGenerator
{
    /// <inheritdoc />
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var mappings = context.SyntaxProvider.ForAttributeWithMetadataName(
            fullyQualifiedMetadataName: "DockCore.Sdk.Serialization.JsonMappedByAttribute`1",
            predicate: static (node, _) => node is TypeDeclarationSyntax,
            transform: JsonContractAnalyzer.ValidateMapping
        );
        context.RegisterSourceOutput(
            source: mappings,
            action: static (output, error) =>
            {
                if (error is not null)
                    output.ReportDiagnostic(diagnostic: error);
            }
        );

        IncrementalValuesProvider<JsonContractAnalysis?> analyses = context.SyntaxProvider.CreateSyntaxProvider(
            predicate: static (node, _) => node is MethodDeclarationSyntax { Identifier.ValueText: "Configure" },
            transform: static (syntax, token) => JsonContractAnalyzer.Analyze(
                declaration: (MethodDeclarationSyntax)syntax.Node,
                semanticModel: syntax.SemanticModel,
                cancellationToken: token
            )
        ).WithTrackingName(name: nameof(JsonContractAnalysis));

        context.RegisterSourceOutput(
            source: analyses,
            action: static (output, analysis) =>
            {
                if (analysis is null)
                    return;

                foreach (Diagnostic diagnostic in analysis.Diagnostics)
                    output.ReportDiagnostic(diagnostic: diagnostic);
            }
        );

        var declarations = analyses.Where(predicate: static analysis => analysis?.Model?.Source is not null)
            .Select(selector: static (analysis, _) => analysis!.Model!);
        var contracts = declarations.Where(predicate: static model => model.Definition is not JsonExtensionModel);
        var extensions = declarations.Where(predicate: static model => model.Definition is JsonExtensionModel);
        var index = contracts.Collect().Combine(provider2: extensions.Collect())
            .Select(selector: static (models, token) => JsonContractIndex.Create(
                contracts: models.Left, extensions: models.Right, cancellationToken: token
            ));

        context.RegisterSourceOutput(
            source: index,
            action: static (output, registry) =>
            {
                foreach (Diagnostic error in registry.Errors)
                    output.ReportDiagnostic(diagnostic: error);

                if (registry.Contracts.Any())
                {
                    output.AddSource(
                        hintName: "JsonContractRegistry.g.cs",
                        source: JsonRegistryEmitter.Render(index: registry)
                    );
                }
            }
        );

        context.RegisterSourceOutput(
            source: contracts.Combine(provider2: index),
            action: static (output, pair) =>
            {
                JsonContractModel model = pair.Left;
                JsonSourceModel source = model.Source!;

                string hint = $"{source.ClassName}.Converter.g.cs";
                if (source.NamespaceName is not null)
                    hint = $"{source.NamespaceName}.{hint}";

                output.AddSource(
                    hintName: hint,
                    source: JsonConverterEmitter.Render(contract: model, source: source, contracts: pair.Right));
            });
    }
}
