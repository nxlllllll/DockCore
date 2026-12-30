using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace DockCore.Validation.Generator;

/// <summary>Связывает отмеченные методы с валидаторами и генерирует их регистрацию в DI.</summary>
[Generator]
public sealed class ValidationGenerator : IIncrementalGenerator
{
    private const string AttributeName = "DockCore.Shared.Validation.ValidateAttribute";
    private const string ValidatorName = "DockCore.Shared.Validation.IValidator`1";

    /// <inheritdoc />
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var methods = FindMethods(context: context, name: AttributeName)
            .Combine(provider2: FindMethods(context: context, name: AttributeName + "`1"))
            .Select(selector: static (pair, _) => pair.Left.AddRange(items: pair.Right));
        var validators = context.SyntaxProvider.CreateSyntaxProvider(
            predicate: static (node, _) => node is TypeDeclarationSyntax { BaseList: not null },
            transform: static (syntax, token) => FindValidator(syntax: syntax, token: token)
        ).Where(predicate: static type => type is not null).Collect();

        context.RegisterSourceOutput(
            source: methods.Combine(provider2: validators).Combine(provider2: context.CompilationProvider),
            action: static (output, input) =>
            {
                var ((targets, candidates), compilation) = input;
                var contract = compilation.GetTypeByMetadataName(fullyQualifiedMetadataName: ValidatorName);
                if (contract is null)
                    return;

                ValidationAnalyzer analyzer = new ValidationAnalyzer(
                    compilation: compilation,
                    contract: contract,
                    validators: candidates.OfType<INamedTypeSymbol>()
                );
                var mappings = analyzer.Analyze(targets: targets, output: output);
                string source = ValidationEmitter.Generate(mappings: mappings);
                output.AddSource(hintName: "GeneratedValidation.g.cs", source: source);
            }
        );
    }

    private static IncrementalValueProvider<ImmutableArray<ValidationTarget>> FindMethods(
        IncrementalGeneratorInitializationContext context,
        string name)
        => context.SyntaxProvider.ForAttributeWithMetadataName(
            fullyQualifiedMetadataName: name,
            predicate: static (node, _) => node is MethodDeclarationSyntax,
            transform: static (syntax, _) =>
            {
                IMethodSymbol method = (IMethodSymbol)syntax.TargetSymbol;
                ImmutableArray<ValidationTarget>.Builder builder = ImmutableArray.CreateBuilder<ValidationTarget>(
                    initialCapacity: syntax.Attributes.Length
                );
                foreach (AttributeData attribute in syntax.Attributes)
                {
                    builder.Add(item: new ValidationTarget(
                        method: method,
                        validator: attribute.AttributeClass!.TypeArguments.FirstOrDefault()
                    ));
                }

                return builder.MoveToImmutable();
            }
        ).SelectMany(selector: static (targets, _) => targets).Collect();

    private static INamedTypeSymbol? FindValidator(GeneratorSyntaxContext syntax, CancellationToken token)
    {
        SemanticModel model = syntax.SemanticModel;
        if (model.GetDeclaredSymbol(declaration: syntax.Node, cancellationToken: token)
            is not INamedTypeSymbol { TypeKind: TypeKind.Class, IsAbstract: false, IsGenericType: false } type)
            return null;

        INamedTypeSymbol? contract = model.Compilation.GetTypeByMetadataName(fullyQualifiedMetadataName: ValidatorName);
        if (type.AllInterfaces.Any(predicate: item =>
            SymbolEqualityComparer.Default.Equals(x: item.OriginalDefinition, y: contract)))
            return type;

        return null;
    }
}
