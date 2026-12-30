using Microsoft.CodeAnalysis;

namespace DockCore.Validation.Generator;

internal sealed class ValidationAnalyzer(
    Compilation compilation,
    INamedTypeSymbol contract,
    IEnumerable<INamedTypeSymbol> validators)
{
    private readonly INamedTypeSymbol[] _validators = validators
        .Distinct<INamedTypeSymbol>(comparer: SymbolEqualityComparer.Default).ToArray();

    internal List<ValidationMapping> Analyze(IEnumerable<ValidationTarget> targets, SourceProductionContext output)
    {
        List<ValidationMapping> mappings = [];
        var groups = targets.GroupBy<ValidationTarget, IMethodSymbol>(
            keySelector: static target => target.Method,
            comparer: SymbolEqualityComparer.Default
        );
        foreach (var group in groups)
        {
            output.CancellationToken.ThrowIfCancellationRequested();
            if (group.Count() > 1)
            {
                output.ReportDiagnostic(diagnostic: Diagnostic.Create(
                    descriptor: ValidationDiagnostics.DuplicateAttribute, location: group.Key.Locations[0]));
                continue;
            }

            INamedTypeSymbol? validator = Resolve(target: group.Single(), output: output);
            if (validator is not null)
            {
                mappings.Add(item: new ValidationMapping(
                    method: group.Key,
                    validator: validator,
                    compilation: compilation
                ));
            }
        }

        return mappings;
    }

    private INamedTypeSymbol? Resolve(ValidationTarget target, SourceProductionContext output)
    {
        IMethodSymbol method = target.Method;
        Location location = method.Locations[0];
        if (!IsSupported(method: method))
        {
            output.ReportDiagnostic(diagnostic: Diagnostic.Create(
                descriptor: ValidationDiagnostics.InvalidMethod, location: location));
            return null;
        }

        ITypeSymbol request = method.Parameters[0].Type;
        INamedTypeSymbol expected = contract.Construct(typeArguments: [request]);
        if (target.Validator is { } selected)
        {
            if (selected is INamedTypeSymbol type && Matches(type: type, expected: expected))
                return type;

            output.ReportDiagnostic(diagnostic: Diagnostic.Create(
                descriptor: ValidationDiagnostics.InvalidValidator,
                location: location,
                messageArgs: [selected, request]
            ));
            return null;
        }

        INamedTypeSymbol[] candidates = _validators.Where(predicate: type => Matches(type: type, expected: expected))
            .ToArray();
        if (candidates.Length == 1)
            return candidates[0];

        if (candidates.Length == 0)
        {
            output.ReportDiagnostic(diagnostic: Diagnostic.Create(
                descriptor: ValidationDiagnostics.MissingValidator, location: location, messageArgs: request));
            return null;
        }

        string names = String.Join(separator: ", ", values: candidates.Select(
            selector: static type => type.ToString()));
        output.ReportDiagnostic(diagnostic: Diagnostic.Create(
            descriptor: ValidationDiagnostics.AmbiguousValidator, location: location, messageArgs: [request, names]));
        return null;
    }

    private bool IsSupported(IMethodSymbol method)
        => method is
        {
            IsStatic: false,
            IsGenericMethod: false,
            DeclaredAccessibility: Accessibility.Public,
            ContainingType: { TypeKind: TypeKind.Class, IsGenericType: false },
            Parameters.Length: 1,
        } && IsRequest(parameter: method.Parameters[0]) &&
            IsAccessible(type: method.ContainingType) &&
            method.ContainingType.GetMembers(name: method.Name).OfType<IMethodSymbol>().Count() == 1;

    private static bool IsRequest(IParameterSymbol parameter)
        => parameter.RefKind == RefKind.None && !parameter.Type.IsRefLikeType &&
            parameter.Type.TypeKind is not (TypeKind.Pointer or TypeKind.FunctionPointer or TypeKind.Dynamic);

    private bool Matches(INamedTypeSymbol type, INamedTypeSymbol expected)
        => type is { TypeKind: TypeKind.Class, IsAbstract: false } &&
            IsAccessible(type: type) &&
            type.AllInterfaces.Contains(item: expected, equalityComparer: SymbolEqualityComparer.Default) &&
            type.InstanceConstructors.Any(predicate: static ctor => ctor.DeclaredAccessibility == Accessibility.Public);

    private bool IsAccessible(INamedTypeSymbol type)
        => !type.IsFileLocal && compilation.IsSymbolAccessibleWithin(symbol: type, within: compilation.Assembly);
}
