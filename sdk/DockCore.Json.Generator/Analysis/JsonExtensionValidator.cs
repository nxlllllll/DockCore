using System.Collections.Immutable;
using DockCore.Json.Generator.Models;
using Microsoft.CodeAnalysis;

namespace DockCore.Json.Generator.Analysis;

/// <summary>Проверяет расширения одной сборки вместе с вариантами родителя.</summary>
internal sealed class JsonExtensionValidator(JsonContractIndex index, ImmutableArray<Diagnostic>.Builder errors)
{
    internal void Validate(ImmutableArray<JsonContractModel> extensions, CancellationToken cancellationToken)
    {
        foreach (IGrouping<string, JsonContractModel> group in extensions.GroupBy(
            keySelector: static model => model.TargetKey, comparer: StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();
            JsonExtensionPoint? parent = FindParent(extension: group.First());
            if (parent is null)
                continue;

            ValidateVariants(parent: parent, extensions: group);
        }
    }

    private JsonExtensionPoint? FindParent(JsonContractModel extension)
    {
        ImmutableArray<JsonExtensionPoint> external = ((JsonExtensionModel)extension.Definition).ExternalParents;
        JsonContractModel? local = index.FindContract(targetKey: extension.TargetKey);
        if (external.Length > 1 || (local is not null && !external.IsEmpty))
        {
            errors.Add(item: Diagnostic.Create(
                descriptor: JsonDiagnostics.AmbiguousContract,
                location: extension.Source!.Location,
                messageArgs: [external[0].Owner, local?.ContractType ?? external[1].Owner, extension.TargetType]
            ));
            return null;
        }

        if (!external.IsEmpty)
            return external[0];

        if (local?.Definition is not JsonDiscriminatorModel { AllowsExtensions: true } parent)
        {
            errors.Add(item: Diagnostic.Create(
                descriptor: JsonDiagnostics.ClosedContract,
                location: extension.Source!.Location,
                messageArgs: [extension.TargetType]
            ));
            return null;
        }

        return new JsonExtensionPoint(
            owner: local.ContractType,
            ignoreCase: parent.Variants.IgnoreCase,
            values: parent.Variants.Cases.Select(selector: static item => item.Value),
            types: parent.Variants.Cases.Select(selector: static item => item.TargetKey)
        );
    }

    private void ValidateVariants(JsonExtensionPoint parent, IEnumerable<JsonContractModel> extensions)
    {
        StringComparer comparer = StringComparer.Ordinal;
        if (parent.IgnoreCase)
            comparer = StringComparer.OrdinalIgnoreCase;

        HashSet<string> values = new HashSet<string>(collection: parent.Values, comparer: comparer);
        HashSet<string> types = new HashSet<string>(collection: parent.Types, comparer: StringComparer.Ordinal);
        foreach (JsonContractModel extension in extensions)
        {
            foreach (JsonVariantModel variant in ((JsonExtensionModel)extension.Definition).Cases)
            {
                if (!values.Add(item: variant.Value) || !types.Add(item: variant.TargetKey))
                {
                    errors.Add(item: Diagnostic.Create(
                        descriptor: JsonDiagnostics.InvalidVariant, location: extension.Source!.Location
                    ));
                }
                else if (index.FindContract(targetKey: variant.TargetKey) is null)
                {
                    errors.Add(item: Diagnostic.Create(
                        descriptor: JsonDiagnostics.MissingVariantContract,
                        location: extension.Source!.Location,
                        messageArgs: [variant.TargetType]
                    ));
                }
                else
                {
                    index.AddParent(contract: extension, variant: variant, errors: errors);
                }
            }
        }
    }
}
