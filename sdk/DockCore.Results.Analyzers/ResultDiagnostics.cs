using Microsoft.CodeAnalysis;

namespace DockCore.Results.Analyzers;

internal static class ResultDiagnostics
{
    internal static readonly DiagnosticDescriptor MissingMarker = Create(
        id: "DCRES001",
        title: "Unclassified result case",
        message: "Case '{0}' must implement ISuccessResult or IFaultedResult"
    );

    internal static readonly DiagnosticDescriptor AmbiguousMarker = Create(
        id: "DCRES002",
        title: "Ambiguous result case",
        message: "Case '{0}' implements both ISuccessResult and IFaultedResult"
    );

    internal static readonly DiagnosticDescriptor Unreachable = Create(
        id: "DCRES003",
        title: "Unreachable result handler",
        message: "No case of '{0}' can match '{1}'"
    );

    internal static readonly DiagnosticDescriptor Shadowed = Create(
        id: "DCRES004",
        title: "Shadowed match handler",
        message: "Earlier Match handlers already cover every match for '{0}'"
    );

    internal static readonly DiagnosticDescriptor Incomplete = Create(
        id: "DCRES005",
        title: "Incomplete result match",
        message: "Handle the remaining cases of '{0}' before Resolve or use Otherwise: {1}"
    );

    private static DiagnosticDescriptor Create(string id, string title, string message)
        => new DiagnosticDescriptor(
            id: id,
            title: title,
            messageFormat: message,
            category: "DockCore.Results",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true
        );
}
