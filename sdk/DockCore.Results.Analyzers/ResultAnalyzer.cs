using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace DockCore.Results.Analyzers;

/// <summary>Проверяет варианты результатов и обработчики цепочек When и Match.</summary>
[DiagnosticAnalyzer(firstLanguage: LanguageNames.CSharp)]
public sealed class ResultAnalyzer : DiagnosticAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
    [
        ResultDiagnostics.MissingMarker,
        ResultDiagnostics.AmbiguousMarker,
        ResultDiagnostics.Unreachable,
        ResultDiagnostics.Shadowed,
        ResultDiagnostics.Incomplete,
    ];

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(analysisMode: GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(action: Start);
    }

    private static void Start(CompilationStartAnalysisContext context)
    {
        var compilation = (CSharpCompilation)context.Compilation;
        const string prefix = "DockCore.Sdk.Results.";
        var result = compilation.GetTypeByMetadataName(fullyQualifiedMetadataName: prefix + "IResult");
        var success = compilation.GetTypeByMetadataName(fullyQualifiedMetadataName: prefix + "ISuccessResult");
        var failure = compilation.GetTypeByMetadataName(fullyQualifiedMetadataName: prefix + "IFaultedResult");
        var flow = compilation.GetTypeByMetadataName(fullyQualifiedMetadataName: prefix + "ResultFlow`1");
        var match = compilation.GetTypeByMetadataName(fullyQualifiedMetadataName: prefix + "ResultMatch`1");
        if (result is null || success is null || failure is null || flow is null || match is null)
            return;

        var analysis = new ResultAnalysis(
            compilation: compilation, result: result, success: success, failure: failure, flow: flow, match: match);
        context.RegisterSyntaxNodeAction(action: analysis.CheckUnion, syntaxKinds: [SyntaxKind.UnionDeclaration]);
        context.RegisterOperationAction(action: analysis.CheckInvocation, operationKinds: [OperationKind.Invocation]);
    }
}
