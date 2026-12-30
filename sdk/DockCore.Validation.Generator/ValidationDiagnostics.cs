using Microsoft.CodeAnalysis;

namespace DockCore.Validation.Generator;

internal static class ValidationDiagnostics
{
    internal static readonly DiagnosticDescriptor InvalidMethod = Create(
        id: "DCVAL001",
        title: "Unsupported validation target",
        message: "Use a public non-overloaded instance method with one request parameter on a non-generic class"
    );

    internal static readonly DiagnosticDescriptor MissingValidator = Create(
        id: "DCVAL002",
        title: "Missing validator",
        message: "No available validator for '{0}' in this assembly. Add one or use [Validate<TValidator>]"
    );

    internal static readonly DiagnosticDescriptor AmbiguousValidator = Create(
        id: "DCVAL003",
        title: "Ambiguous validator",
        message: "Multiple validators for '{0}': {1}. Select one with [Validate<TValidator>]"
    );

    internal static readonly DiagnosticDescriptor InvalidValidator = Create(
        id: "DCVAL004",
        title: "Invalid validator",
        message: "'{0}' must be an accessible concrete IValidator<{1}> with a public constructor"
    );

    internal static readonly DiagnosticDescriptor DuplicateAttribute = Create(
        id: "DCVAL005",
        title: "Conflicting validation attributes",
        message: "Apply either [Validate] or [Validate<TValidator>] to the method"
    );

    private static DiagnosticDescriptor Create(string id, string title, string message)
        => new DiagnosticDescriptor(
            id: id,
            title: title,
            messageFormat: message,
            category: "DockCore.Validation",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true
        );
}
