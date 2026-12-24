using DockCore.Json.Generator.Analysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace DockCore.Json.Generator;

/// <summary>Генерирует поиск кодов встроенных ошибок без загрузки метаданных во время выполнения.</summary>
[Generator]
public sealed class ErrorCodeGenerator : IIncrementalGenerator
{
    /// <inheritdoc />
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var codes = context.SyntaxProvider.ForAttributeWithMetadataName(
            fullyQualifiedMetadataName: "DockCore.Sdk.Errors.ErrorCodeAttribute",
            predicate: static (node, _) => node is TypeDeclarationSyntax,
            transform: static (syntax, _) =>
            {
                AttributeData attribute = syntax.Attributes[0];
                Compilation compilation = syntax.SemanticModel.Compilation;
                if (!SymbolEqualityComparer.Default.Equals(
                    x: attribute.AttributeClass?.ContainingAssembly, y: compilation.Assembly))
                    return null;

                if (syntax.TargetSymbol is not INamedTypeSymbol { IsGenericType: false, IsFileLocal: false } type ||
                    !compilation.IsSymbolAccessibleWithin(symbol: type, within: compilation.Assembly) ||
                    attribute.ConstructorArguments.Length != 1 ||
                    attribute.ConstructorArguments[0].Value is not string code ||
                    String.IsNullOrWhiteSpace(value: code))
                    return null;

                return new
                {
                    Type = type.GetContractKey(),
                    Code = SymbolDisplay.FormatLiteral(value: code, quote: true),
                };
            }
        ).Where(predicate: static code => code is not null);

        context.RegisterSourceOutput(
            source: codes.Collect(),
            action: static (output, items) =>
            {
                if (items.IsEmpty)
                    return;

                output.AddSource(
                    hintName: "ErrorCodeAttribute.g.cs",
                    source: TemplateRenderer.Render(name: "ErrorCodeAttribute.scriban", model: new
                    {
                        Codes = items.OrderBy(keySelector: static item => item!.Type, comparer: StringComparer.Ordinal)
                            .ToArray(),
                    })
                );
            }
        );
    }
}
