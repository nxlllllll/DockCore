using DockCore.Json.Generator.Analysis;
using DockCore.Json.Generator.Models;
using Microsoft.CodeAnalysis.CSharp;

namespace DockCore.Json.Generator;

/// <summary>Публикует реестр конвертеров и сведения об открытых дискриминаторах.</summary>
internal static class JsonRegistryEmitter
{
    internal static string Render(JsonContractIndex index)
    {
        JsonContractModel[] contracts = index.Contracts.OrderBy(
            keySelector: static contract => contract.ContractType, comparer: StringComparer.Ordinal
        ).ToArray();
        var open = contracts
            .Where(predicate: static contract =>
                contract.Definition is JsonDiscriminatorModel { AllowsExtensions: true })
            .Select(selector: contract =>
            {
                JsonVariantsModel variants = ((JsonDiscriminatorModel)contract.Definition).Variants;
                return new
                {
                    Target = contract.TargetKey,
                    variants.IgnoreCase,
                    Cases = index.GetCases(contract: contract).Select(selector: static item => new
                    {
                        Value = SymbolDisplay.FormatLiteral(value: item.Value, quote: true),
                        item.TargetKey,
                    }).ToArray(),
                };
            }).ToArray();

        return TemplateRenderer.Render(name: "JsonContractRegistry.scriban", model: new
        {
            Contracts = contracts.Select(selector: static contract => contract.ContractType).ToArray(),
            OpenContracts = open,
        });
    }
}
