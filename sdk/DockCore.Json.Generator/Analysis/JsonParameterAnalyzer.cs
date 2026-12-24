using System.Collections.Immutable;
using DockCore.Json.Generator.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace DockCore.Json.Generator.Analysis;

/// <summary>Проверяет прямое чтение именованных полей в доступном теле фабрики.</summary>
internal sealed class JsonParameterAnalyzer(Compilation compilation, CancellationToken cancellationToken)
{
    private const string ParametersName = "DockCore.Sdk.Creation.ICreationParameters`1";

    internal ImmutableArray<Diagnostic>.Builder Diagnostics { get; } = ImmutableArray.CreateBuilder<Diagnostic>();

    internal void Analyze(IMethodSymbol method, IEnumerable<JsonFieldModel> fields, IOperation? body = null)
    {
        if (method.Parameters.LastOrDefault() is not { Type: INamedTypeSymbol type } parameter ||
            !SymbolEqualityComparer.Default.Equals(
                x: type.OriginalDefinition,
                y: compilation.GetTypeByMetadataName(fullyQualifiedMetadataName: ParametersName)))
            return;

        body ??= method.GetBody(compilation: compilation, cancellationToken: cancellationToken);
        if (body is null)
            return;

        var properties = fields.ToDictionary(
            keySelector: static field => field.PropertyName, comparer: StringComparer.Ordinal);
        foreach (IOperation operation in body.Descendants())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (operation is IInvocationOperation
                {
                    TargetMethod: { Name: "Get", Arity: 1, IsStatic: false },
                    Instance: IParameterReferenceOperation receiver,
                    Arguments.Length: 1,
                } call && SymbolEqualityComparer.Default.Equals(x: receiver.Parameter, y: parameter))
                Check(call: call, properties: properties, model: type.TypeArguments[0]);
        }
    }

    private void Check(
        IInvocationOperation call,
        Dictionary<string, JsonFieldModel> properties,
        ITypeSymbol model)
    {
        IOperation key = call.Arguments[0].Value;
        if (key.ConstantValue is not { HasValue: true, Value: string name })
            return;

        if (!properties.TryGetValue(key: name, value: out var field) || field.Argument is not { } argument)
        {
            Diagnostics.Add(item: Diagnostic.Create(
                descriptor: JsonDiagnostics.InvalidParameter,
                location: key.Syntax.GetLocation(),
                messageArgs: [name, model]));
            return;
        }

        ITypeSymbol requested = call.TargetMethod.TypeArguments[0];
        if (!String.Equals(
            a: requested.GetContractKey(), b: argument.RuntimeType, comparisonType: StringComparison.Ordinal))
        {
            Diagnostics.Add(item: Diagnostic.Create(
                descriptor: JsonDiagnostics.InvalidParameterType,
                location: call.Syntax.GetLocation(),
                messageArgs: [name, argument.Type, requested.TypeName()]));
            return;
        }

        if (requested.IsReferenceType && requested.NullableAnnotation == NullableAnnotation.NotAnnotated &&
            argument.Type.EndsWith(value: "?", comparisonType: StringComparison.Ordinal))
        {
            Diagnostics.Add(item: Diagnostic.Create(
                descriptor: JsonDiagnostics.NullableParameter,
                location: call.Syntax.GetLocation(),
                messageArgs: [name, argument.Type]));
        }

        if (key is ILiteralOperation)
        {
            Diagnostics.Add(item: Diagnostic.Create(
                descriptor: JsonDiagnostics.LiteralParameter,
                location: key.Syntax.GetLocation(),
                messageArgs: [name]));
        }
    }
}
