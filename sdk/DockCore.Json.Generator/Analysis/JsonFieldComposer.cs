using DockCore.Json.Generator.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace DockCore.Json.Generator.Analysis;

/// <summary>Встраивает поля в порядке объявления. Фабрика остаётся у конечного контракта.</summary>
internal sealed class JsonFieldComposer(Compilation compilation, CancellationToken cancellationToken)
{
    private readonly HashSet<ISymbol> _sources = new HashSet<ISymbol>(comparer: SymbolEqualityComparer.Default);
    private readonly HashSet<string> _properties = new HashSet<string>(comparer: StringComparer.Ordinal);
    private readonly HashSet<string> _names = new HashSet<string>(comparer: StringComparer.Ordinal);

    internal List<IInvocationOperation> Calls { get; } = [];

    internal Diagnostic? Expand(IEnumerable<IInvocationOperation> calls, ITypeSymbol target)
    {
        foreach (IInvocationOperation call in calls)
        {
            cancellationToken.ThrowIfCancellationRequested();
            switch (call.TargetMethod.Name)
            {
                case "Inherit" or "Include":
                    Diagnostic? error = ExpandSource(call: call, target: target);
                    if (error is not null)
                        return error;

                    break;
                default:
                    Calls.Add(item: call);
                    break;
            }
        }

        return null;
    }

    private Diagnostic? ExpandSource(IInvocationOperation call, ITypeSymbol target)
    {
        bool inherit = call.TargetMethod.Name is "Inherit";
        string expected = "JsonFragment<T>";
        string definition = JsonContractAnalyzer.FragmentName;
        if (inherit)
        {
            expected = "JsonContract<T>";
            definition = JsonContractAnalyzer.ContractName;
        }

        if (call.TargetMethod.TypeArguments[0] is not INamedTypeSymbol source ||
            source.IsGenericType || source.BaseType is not { } schema ||
            !SymbolEqualityComparer.Default.Equals(
                x: schema.OriginalDefinition,
                y: compilation.GetTypeByMetadataName(fullyQualifiedMetadataName: definition)))
            return Invalid(call: call, target: target, reason: $"expected a local {expected}");

        ITypeSymbol owner = schema.TypeArguments[0];
        if (!IsCompatible(target: target, owner: owner, inherit: inherit))
            return Invalid(call: call, target: target, reason: $"incompatible model '{owner}'");

        if (!_sources.Add(item: source))
            return Invalid(call: call, target: target, reason: $"cycle or repeated source '{source}'");

        IMethodSymbol? method = source.GetMembers(name: "Configure").OfType<IMethodSymbol>()
            .FirstOrDefault(predicate: static member => member.IsOverride);
        IMethodBodyOperation? body = method?.GetBody(compilation: compilation, cancellationToken: cancellationToken);
        if (body is null || (body.ExpressionBody ?? body.BlockBody)?.ReturnedValue()
            .Chain(parameter: method!.Parameters[0]) is not { Count: > 0 } chain ||
            chain.Last().TargetMethod.Name is not ("Create" or "Build"))
            return Invalid(call: call, target: target, reason: $"'{source}' must declare local object fields");

        return Expand(calls: chain.Take(count: chain.Count - 1), target: owner);
    }

    private static bool IsCompatible(ITypeSymbol target, ITypeSymbol owner, bool inherit)
    {
        if (!inherit && (SymbolEqualityComparer.Default.Equals(x: target, y: owner) ||
            target.AllInterfaces.Contains(value: owner, comparer: SymbolEqualityComparer.Default)))
            return true;

        for (ITypeSymbol? parent = target.BaseType; parent is not null; parent = parent.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(x: parent, y: owner))
                return true;
        }

        return false;
    }

    internal Diagnostic? CheckField(IInvocationOperation call, JsonFieldModel field, ITypeSymbol target)
    {
        ITypeSymbol owner = call.TargetMethod.ContainingType.ContainingType.TypeArguments[0];
        if (!SymbolEqualityComparer.Default.Equals(x: target, y: owner))
            field.ReceiverType = owner.TypeName();

        if (!_properties.Add(item: field.PropertyName))
            return Invalid(call: call, target: target, reason: $"duplicate property '{field.PropertyName}'");

        string name = field.JsonName ?? field.PropertyName;
        if (field is not JsonFlattenFieldModel { OnlyWhenNested: false } && !_names.Add(item: name))
            return Invalid(call: call, target: target, reason: $"duplicate JSON name '{name}'");

        return null;
    }

    private static Diagnostic Invalid(IInvocationOperation call, ITypeSymbol target, string reason)
        => Diagnostic.Create(
            descriptor: JsonDiagnostics.InvalidComposition,
            location: call.Syntax.GetLocation(),
            messageArgs: [target, reason]);
}
