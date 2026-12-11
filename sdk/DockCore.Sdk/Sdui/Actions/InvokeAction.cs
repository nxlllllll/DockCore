using System.Text.Json.Nodes;
using DockCore.Sdk.Sdui.Attributes;
using DockCore.Sdk.Sdui.Enums;
using DockCore.Sdk.Sdui.Models;

namespace DockCore.Sdk.Sdui.Actions;

/// <summary>
/// Действие выполнения команды модуля на узле
/// через Control Plane (POST /api/sdui/actions).
/// </summary>
[SduiAction(typeName: "invoke")]
public sealed record InvokeAction : SduiAction
{
    public required string NodeId { get; init; }

    public required string ModuleId { get; init; }

    public required string Command { get; init; }

    public JsonObject? Payload { get; init; }

    public SduiActionRisk Risk { get; init; } = SduiActionRisk.Safe;

    public SduiConfirmation? Confirmation { get; init; }
}
