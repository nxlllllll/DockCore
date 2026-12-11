using System.Text.Json.Nodes;

namespace DockCore.Sdk.Sdui.Models;

/// <summary>
/// Запрос клиента на выполнение команды модуля
/// через POST /api/sdui/actions.
/// </summary>
public sealed record SduiActionRequest
{
    public int ContractVersion { get; init; } = SduiContract.VersionNumber;

    public required string NodeId { get; init; }

    public required string ModuleId { get; init; }

    public required string Command { get; init; }

    public JsonObject? Payload { get; init; }

    public string? ConfirmedInput { get; init; }
}
