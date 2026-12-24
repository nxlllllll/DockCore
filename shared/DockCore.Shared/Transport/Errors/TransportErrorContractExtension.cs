using DockCore.Sdk.Errors;
using DockCore.Sdk.Modules.Errors;
using DockCore.Sdk.Serialization;

namespace DockCore.Shared.Transport.Errors;

/// <summary>Добавляет к ошибкам SDK варианты из сборки транспорта.</summary>
internal sealed partial class TransportErrorContractExtension : JsonContractExtension<ModuleError>
{
    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    protected override JsonDefinition Configure(JsonBuilder builder)
        => builder.FromAttribute<ErrorCodeAttribute>();
}
