namespace DockCore.Json.Generator.Models;

/// <summary>Связь варианта с контрактом, который объявляет его дискриминатор.</summary>
internal sealed class JsonParentModel(JsonContractModel contract, string value)
{
    internal JsonContractModel Contract { get; } = contract;
    internal string Value { get; } = value;
    internal bool IsExternal => Contract.Definition is JsonExtensionModel;
}
