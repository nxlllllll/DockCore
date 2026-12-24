using Microsoft.CodeAnalysis;

namespace DockCore.Json.Generator.Analysis;

internal static class JsonDiagnostics
{
    internal static readonly DiagnosticDescriptor InvalidSelector = new DiagnosticDescriptor(
        id: "DCJSON001",
        title: "Invalid JSON property selector",
        messageFormat: "Select a property directly on the lambda parameter",
        category: "DockCore.Json",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    internal static readonly DiagnosticDescriptor NonConstantOption = new DiagnosticDescriptor(
        id: "DCJSON002",
        title: "Non-constant JSON field option",
        messageFormat: "Supply a compile-time constant for '{0}'",
        category: "DockCore.Json",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    internal static readonly DiagnosticDescriptor InvalidChain = new DiagnosticDescriptor(
        id: "DCJSON003",
        title: "Unsupported JSON contract expression",
        messageFormat: "Return a single fluent chain starting with the Configure parameter",
        category: "DockCore.Json",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    internal static readonly DiagnosticDescriptor InvalidVariant = new DiagnosticDescriptor(
        id: "DCJSON004",
        title: "Invalid JSON discriminator mapping",
        messageFormat: "Use a unique non-blank value and a distinct concrete variant type",
        category: "DockCore.Json",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    internal static readonly DiagnosticDescriptor InvalidContract = new DiagnosticDescriptor(
        id: "DCJSON005",
        title: "Unsupported JSON contract declaration",
        messageFormat: "Declare the partial JSON contract as a non-generic top-level class with assembly visibility",
        category: "DockCore.Json",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    internal static readonly DiagnosticDescriptor InvalidFactory = new DiagnosticDescriptor(
        id: "DCJSON006",
        title: "Unsupported JSON contract factory",
        messageFormat: "Use a static method or a lambda without references to the contract instance or builder",
        category: "DockCore.Json",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    internal static readonly DiagnosticDescriptor AmbiguousContract = new DiagnosticDescriptor(
        id: "DCJSON007",
        title: "Ambiguous JSON contract",
        messageFormat: "Both '{0}' and '{1}' generate converters for '{2}'. Keep one partial contract per type.",
        category: "DockCore.Json",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    internal static readonly DiagnosticDescriptor InvalidMapping = new DiagnosticDescriptor(
        id: "DCJSON008",
        title: "Incorrect JSON contract mapping",
        messageFormat: "'{0}' must derive from JsonContract<{1}> to describe '{1}'",
        category: "DockCore.Json",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    internal static readonly DiagnosticDescriptor AmbiguousParent = new DiagnosticDescriptor(
        id: "DCJSON009",
        title: "Ambiguous parent JSON contract",
        messageFormat: "Both '{0}' and '{1}' declare '{2}' as a variant. Keep one parent contract per variant.",
        category: "DockCore.Json",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    internal static readonly DiagnosticDescriptor ClosedContract = new DiagnosticDescriptor(
        id: "DCJSON010",
        title: "JSON contract is not open for extensions",
        messageFormat: "Declare a partial contract for '{0}' with Discriminator(...).AllowExtensions()",
        category: "DockCore.Json",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    internal static readonly DiagnosticDescriptor MissingVariantContract = new DiagnosticDescriptor(
        id: "DCJSON011",
        title: "Missing JSON variant contract",
        messageFormat: "Add a partial JsonContract<{0}> in the assembly declaring the extension",
        category: "DockCore.Json",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    internal static readonly DiagnosticDescriptor InvalidOpenness = new DiagnosticDescriptor(
        id: "DCJSON012",
        title: "Invalid AllowExtensions call",
        messageFormat: "Use AllowExtensions only once on a model discriminator, outside Flatten",
        category: "DockCore.Json",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    internal static readonly DiagnosticDescriptor InvalidCreation = new DiagnosticDescriptor(
        id: "DCJSON013",
        title: "Invalid JSON creation mode",
        messageFormat: "Cannot create '{0}': {1}",
        category: "DockCore.Json",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    internal static readonly DiagnosticDescriptor InvalidComposition = new DiagnosticDescriptor(
        id: "DCJSON014",
        title: "Invalid JSON field composition",
        messageFormat: "Cannot compose fields for '{0}': {1}",
        category: "DockCore.Json",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    internal static readonly DiagnosticDescriptor InvalidParameter = new DiagnosticDescriptor(
        id: "DCJSON015",
        title: "Invalid creation parameter",
        messageFormat: "'{0}' is not a readable property of '{1}'",
        category: "DockCore.Json",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    internal static readonly DiagnosticDescriptor InvalidParameterType = new DiagnosticDescriptor(
        id: "DCJSON016",
        title: "Incorrect creation parameter type",
        messageFormat: "Property '{0}' supplies '{1}', but Get requested '{2}'",
        category: "DockCore.Json",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    internal static readonly DiagnosticDescriptor NullableParameter = new DiagnosticDescriptor(
        id: "DCJSON017",
        title: "Nullable creation parameter",
        messageFormat: "Use Get<{1}> for nullable property '{0}'",
        category: "DockCore.Json",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true
    );

    internal static readonly DiagnosticDescriptor LiteralParameter = new DiagnosticDescriptor(
        id: "DCJSON018",
        title: "Literal creation parameter name",
        messageFormat: "Use nameof for the creation parameter '{0}'",
        category: "DockCore.Json",
        defaultSeverity: DiagnosticSeverity.Info,
        isEnabledByDefault: true
    );

    internal static readonly DiagnosticDescriptor InvalidFields = new DiagnosticDescriptor(
        id: "DCJSON019",
        title: "Invalid generated JSON fields type",
        messageFormat: "Use Create<{0}> on a partial contract with a unique generated type name",
        category: "DockCore.Json",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    internal static readonly DiagnosticDescriptor MissingCoverageExclusion = new DiagnosticDescriptor(
        id: "DCJSON020",
        title: "Exclude declarative JSON configuration from code coverage",
        messageFormat: "Apply [ExcludeFromCodeCoverage] to Configure to prevent mutation of the JSON definition",
        category: "DockCore.Json",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true
    );
}
