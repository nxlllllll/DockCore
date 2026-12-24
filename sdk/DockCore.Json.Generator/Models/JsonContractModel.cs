namespace DockCore.Json.Generator.Models;

internal sealed class JsonContractModel(
    string contractType,
    string targetType,
    string targetKey,
    JsonDefinitionModel definition,
    JsonSourceModel? source)
{
    internal string ContractType { get; } = contractType;
    internal string TargetType { get; } = targetType;
    internal string TargetKey { get; } = targetKey;
    internal JsonDefinitionModel Definition { get; } = definition;
    internal JsonSourceModel? Source { get; } = source;
}
