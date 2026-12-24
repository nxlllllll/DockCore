using System.Collections.Immutable;
using System.Composition;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;
using Microsoft.CodeAnalysis.Simplification;

namespace DockCore.Json.CodeFixes;

/// <summary>Добавляет исключение из покрытия только к декларации Configure.</summary>
[ExportCodeFixProvider(firstLanguage: LanguageNames.CSharp, Name = nameof(JsonCoverageCodeFixProvider))]
[Shared]
public sealed class JsonCoverageCodeFixProvider : CodeFixProvider
{
    private const string Title = "Exclude Configure from code coverage";

    /// <inheritdoc />
    public override ImmutableArray<string> FixableDiagnosticIds => ["DCJSON020"];

    /// <inheritdoc />
    public override FixAllProvider GetFixAllProvider()
        => WellKnownFixAllProviders.BatchFixer;

    /// <inheritdoc />
    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        SyntaxNode? root = await context.Document.GetSyntaxRootAsync(cancellationToken: context.CancellationToken)
            .ConfigureAwait(continueOnCapturedContext: false);
        if (root?.FindToken(position: context.Span.Start).Parent is not MethodDeclarationSyntax method)
            return;

        context.RegisterCodeFix(
            action: CodeAction.Create(
                title: Title,
                createChangedDocument: _ => Task.FromResult(result: AddExclusion(
                    document: context.Document,
                    root: root,
                    method: method
                )),
                equivalenceKey: nameof(JsonCoverageCodeFixProvider)
            ),
            diagnostics: context.Diagnostics
        );
    }

    private static Document AddExclusion(Document document, SyntaxNode root, MethodDeclarationSyntax method)
    {
        NameSyntax name = SyntaxFactory.ParseName(
            text: "global::System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverageAttribute"
        ).WithAdditionalAnnotations(annotations: [Simplifier.Annotation, Simplifier.AddImportsAnnotation]);
        AttributeSyntax attribute = SyntaxFactory.Attribute(name: name);
        AttributeListSyntax list = SyntaxFactory.AttributeList(
            attributes: SyntaxFactory.SingletonSeparatedList(node: attribute)
        );
        MethodDeclarationSyntax updated = method.WithoutLeadingTrivia()
            .AddAttributeLists(items: [list])
            .WithLeadingTrivia(trivia: method.GetLeadingTrivia())
            .WithAdditionalAnnotations(annotations: [Formatter.Annotation]);
        return document.WithSyntaxRoot(root: root.ReplaceNode(oldNode: method, newNode: updated));
    }
}
