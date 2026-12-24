using System.Collections.Immutable;
using DockCore.Json.Generator.Models;
using Microsoft.CodeAnalysis;

namespace DockCore.Json.Generator.Analysis;

/// <summary>Сопоставляет типы моделей с генерируемыми контрактами текущей сборки.</summary>
internal sealed class JsonContractIndex
{
    private readonly Dictionary<string, JsonContractModel> _contracts = new Dictionary<string, JsonContractModel>(
        comparer: StringComparer.Ordinal
    );

    private readonly Dictionary<string, JsonParentModel> _parents = new Dictionary<string, JsonParentModel>(
        comparer: StringComparer.Ordinal
    );

    private readonly Dictionary<string, List<JsonVariantModel>> _extensions =
        new Dictionary<string, List<JsonVariantModel>>(comparer: StringComparer.Ordinal);

    internal IEnumerable<JsonContractModel> Contracts => _contracts.Values;

    internal ImmutableArray<Diagnostic> Errors { get; private set; }

    internal static JsonContractIndex Create(
        ImmutableArray<JsonContractModel> contracts,
        ImmutableArray<JsonContractModel> extensions,
        CancellationToken cancellationToken)
    {
        JsonContractIndex index = new JsonContractIndex();
        ImmutableArray<Diagnostic>.Builder errors = ImmutableArray.CreateBuilder<Diagnostic>();
        foreach (IGrouping<string, JsonContractModel> group in contracts.GroupBy(
            keySelector: static contract => contract.TargetKey,
            comparer: StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();
            JsonContractModel first = group.First();
            if (group.Count() == 1)
            {
                index._contracts.Add(key: group.Key, value: first);
                continue;
            }

            foreach (JsonContractModel duplicate in group.Skip(count: 1))
            {
                errors.Add(item: Diagnostic.Create(
                    descriptor: JsonDiagnostics.AmbiguousContract,
                    location: duplicate.Source!.Location,
                    additionalLocations: [first.Source!.Location],
                    messageArgs: [first.ContractType, duplicate.ContractType, group.Key]
                ));
            }
        }

        foreach (JsonContractModel contract in contracts)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (contract.Definition is not JsonDiscriminatorModel discriminator ||
                !index._contracts.ContainsKey(key: contract.TargetKey))
                continue;

            foreach (JsonVariantModel variant in discriminator.Variants.Cases)
            {
                if (!index._contracts.ContainsKey(key: variant.TargetKey))
                    continue;

                index.AddParent(contract: contract, variant: variant, errors: errors);
            }
        }

        if (!extensions.IsEmpty)
        {
            JsonExtensionValidator validator = new JsonExtensionValidator(index: index, errors: errors);
            validator.Validate(extensions: extensions, cancellationToken: cancellationToken);
        }

        index.Errors = errors.ToImmutable();
        return index;
    }

    internal void AddParent(
        JsonContractModel contract,
        JsonVariantModel variant,
        ImmutableArray<Diagnostic>.Builder errors)
    {
        if (FindParent(targetKey: variant.TargetKey) is { } parent)
        {
            errors.Add(item: Diagnostic.Create(
                descriptor: JsonDiagnostics.AmbiguousParent,
                location: contract.Source!.Location,
                additionalLocations: [parent.Contract.Source!.Location],
                messageArgs: [parent.Contract.ContractType, contract.ContractType, variant.TargetKey]
            ));
            return;
        }

        JsonContractModel? local = FindContract(targetKey: contract.TargetKey);
        _parents.Add(
            key: variant.TargetKey,
            value: new JsonParentModel(contract: local ?? contract, value: variant.Value)
        );

        // Локальные расширения входят в код и метаданные самого дискриминатора.
        if (local is null || contract.Definition is not JsonExtensionModel)
            return;

        if (!_extensions.TryGetValue(key: local.TargetKey, value: out List<JsonVariantModel>? cases))
        {
            cases = new List<JsonVariantModel>();
            _extensions.Add(key: local.TargetKey, value: cases);
        }

        cases.Add(item: variant);
    }

    internal IEnumerable<JsonVariantModel> GetCases(JsonContractModel contract)
    {
        ImmutableArray<JsonVariantModel> cases = ((JsonDiscriminatorModel)contract.Definition).Variants.Cases;
        if (_extensions.TryGetValue(key: contract.TargetKey, value: out List<JsonVariantModel>? extra))
            return cases.Concat(second: extra);

        return cases;
    }

    internal JsonParentModel? FindParent(string targetKey)
    {
        _parents.TryGetValue(key: targetKey, value: out JsonParentModel? parent);
        return parent;
    }

    internal IEnumerable<JsonParentModel> GetParents(string targetKey)
    {
        Stack<JsonParentModel> parents = new Stack<JsonParentModel>();
        while (FindParent(targetKey: targetKey) is { } parent)
        {
            parents.Push(item: parent);
            targetKey = parent.Contract.TargetKey;
        }

        return parents;
    }

    internal JsonContractModel? FindContract(string targetKey)
    {
        _contracts.TryGetValue(key: targetKey, value: out JsonContractModel? contract);
        return contract;
    }
}
