using System.Text.Json.Nodes;
using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Modules;

namespace DockCore.Sdk.Sdui.Models;

/// <summary>
/// Запрос клиента на выполнение команды модуля
/// через POST /api/sdui/actions.
/// </summary>
public sealed record SduiActionRequest : IModuleRequest
{
    public Version ContractVersion { get; init; } = SduiContract.Version;

    /// <summary>Идентификатор целевого узла.</summary>
    public required NodeId NodeId { get; init; }

    /// <summary>Идентификатор модуля на узле.</summary>
    public required ModuleId ModuleId { get; init; }

    public required string Command { get; init; }

    public JsonObject? Payload { get; init; }

    public string? ConfirmedInput { get; init; }
}
