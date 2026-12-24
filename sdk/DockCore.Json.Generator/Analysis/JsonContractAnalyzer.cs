using DockCore.Json.Generator.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace DockCore.Json.Generator.Analysis;

internal static class JsonContractAnalyzer
{
    internal const string FragmentName = "DockCore.Sdk.Serialization.JsonFragment`1";
    internal const string ContractName = "DockCore.Sdk.Serialization.JsonContract`1";
    private const string ExtensionName = "DockCore.Sdk.Serialization.JsonContractExtension`1";

    internal static Diagnostic? ValidateMapping(
        GeneratorAttributeSyntaxContext context,
        CancellationToken cancellationToken)
    {
        AttributeData attribute = context.Attributes[0];
        ITypeSymbol contract = attribute.AttributeClass!.TypeArguments[0];
        INamedTypeSymbol? definition = context.SemanticModel.Compilation.GetTypeByMetadataName(
            fullyQualifiedMetadataName: ContractName
        );

        for (INamedTypeSymbol? type = contract as INamedTypeSymbol; type is not null; type = type.BaseType)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (SymbolEqualityComparer.Default.Equals(x: type.OriginalDefinition, y: definition) &&
                SymbolEqualityComparer.Default.Equals(x: type.TypeArguments[0], y: context.TargetSymbol))
                return null;
        }

        SyntaxNode syntax = attribute.ApplicationSyntaxReference!.GetSyntax(cancellationToken: cancellationToken);
        return Diagnostic.Create(
            descriptor: JsonDiagnostics.InvalidMapping,
            location: syntax.GetLocation(),
            messageArgs: [contract, context.TargetSymbol]
        );
    }

    internal static JsonConfigurationKind? GetConfigurationKind(IMethodSymbol method, Compilation compilation)
    {
        if (method.Name is not "Configure" || method.IsAbstract || method.OverriddenMethod is not { } configure)
            return null;

        INamedTypeSymbol definition = configure.ContainingType.OriginalDefinition;
        if (SymbolEqualityComparer.Default.Equals(
            x: definition, y: compilation.GetTypeByMetadataName(fullyQualifiedMetadataName: ContractName)))
            return JsonConfigurationKind.Contract;

        if (SymbolEqualityComparer.Default.Equals(
            x: definition, y: compilation.GetTypeByMetadataName(fullyQualifiedMetadataName: FragmentName)))
            return JsonConfigurationKind.Fragment;

        if (SymbolEqualityComparer.Default.Equals(
            x: definition, y: compilation.GetTypeByMetadataName(fullyQualifiedMetadataName: ExtensionName)))
            return JsonConfigurationKind.Extension;

        return null;
    }

    internal static JsonContractAnalysis? Analyze(
        MethodDeclarationSyntax declaration,
        SemanticModel semanticModel,
        CancellationToken cancellationToken,
        SyntaxTree? fieldsTree = null)
    {
        IMethodSymbol? method = semanticModel.GetDeclaredSymbol(
            declarationSyntax: declaration,
            cancellationToken: cancellationToken);
        if (method?.OverriddenMethod is not { } configure)
            return null;

        INamedTypeSymbol contract = configure.ContainingType;
        Compilation compilation = semanticModel.Compilation;
        JsonConfigurationKind? kind = GetConfigurationKind(method: method, compilation: compilation);
        if (kind is null)
            return null;

        if (semanticModel.GetOperation(node: declaration, cancellationToken: cancellationToken)
            is not IMethodBodyOperation body)
            return null;

        IOperation? result = (body.ExpressionBody ?? body.BlockBody)?.ReturnedValue();
        if (fieldsTree is null && result is not null &&
            JsonFieldsBinder.BindUnknown(
                result: result,
                contract: method.ContainingType,
                compilation: compilation,
                cancellationToken: cancellationToken) is { } generated)
        {
            Compilation bound = compilation.AddSyntaxTrees(trees: [generated]);
            return Analyze(
                declaration: declaration,
                semanticModel: bound.GetSemanticModel(syntaxTree: declaration.SyntaxTree),
                cancellationToken: cancellationToken,
                fieldsTree: generated);
        }

        if (result is IInvalidOperation)
            return null;

        JsonDefinitionAnalyzer analyzer = new JsonDefinitionAnalyzer(
            compilation: compilation,
            cancellationToken: cancellationToken,
            fieldsTree: fieldsTree
        );
        JsonDefinitionModel? model = analyzer.Analyze(
            expression: result,
            parameter: method.Parameters[0],
            isExtension: kind is JsonConfigurationKind.Extension
        );
        if (model is null)
        {
            return new JsonContractAnalysis(error: analyzer.Error ?? Diagnostic.Create(
                descriptor: JsonDiagnostics.InvalidChain,
                location: (result?.Syntax ?? declaration).GetLocation()
            ));
        }

        if (kind is JsonConfigurationKind.Fragment)
            return null;

        JsonSourceModel? source = null;
        if (declaration.Parent is ClassDeclarationSyntax type && type.Modifiers.Any(kind: SyntaxKind.PartialKeyword))
        {
            if (method.ContainingType is { IsGenericType: true } or { ContainingType: not null } or { IsFileLocal: true })
            {
                return new JsonContractAnalysis(error: Diagnostic.Create(
                    descriptor: JsonDiagnostics.InvalidContract,
                    location: type.Identifier.GetLocation()
                ));
            }

            source = Source(type: type, symbol: method.ContainingType);
        }

        return new JsonContractAnalysis(model: new JsonContractModel(
            contractType: method.ContainingType.TypeName(),
            targetType: contract.TypeArguments[0].TypeName(),
            targetKey: contract.TypeArguments[0].GetContractKey(),
            definition: model,
            source: source
        ), diagnostics: analyzer.Parameters.Diagnostics.ToImmutable());
    }

    private static JsonSourceModel Source(
        ClassDeclarationSyntax type,
        INamedTypeSymbol symbol)
    {
        IEnumerable<UsingDirectiveSyntax> imports = type.SyntaxTree.GetCompilationUnitRoot().Usings
            .Where(predicate: static item => !item.GlobalKeyword.IsKind(kind: SyntaxKind.GlobalKeyword))
            .Concat(second: type.Ancestors().OfType<BaseNamespaceDeclarationSyntax>()
                .SelectMany(selector: static scope => scope.Usings));

        string? namespaceName = null;
        if (!symbol.ContainingNamespace.IsGlobalNamespace)
            namespaceName = symbol.ContainingNamespace.ToDisplayString();

        return new JsonSourceModel(
            imports: String.Join(
                separator: "\n",
                values: imports.Select(selector: static item => item.ToString())
            ),
            namespaceName: namespaceName,
            className: type.Identifier.Text,
            location: type.Identifier.GetLocation()
        );
    }
}
