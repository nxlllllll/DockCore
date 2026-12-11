using DockCore.Sdk.Sdui.Nodes;

namespace DockCore.Sdk.Sdui.Models;

/// <summary>
/// Корневой конверт SDUI-экрана для эндпоинтов
/// GET /api/sdui/... и POST /api/sdui/actions.
/// </summary>
public sealed record SduiScreen
{
    public int ContractVersion { get; init; } = SduiContract.VersionNumber;

    public required string ScreenId { get; init; }

    public required string Title { get; init; }

    public string? Subtitle { get; init; }

    public SduiBadge? Badge { get; init; }

    public IReadOnlyList<SduiMenuItem>? Menu { get; init; }

    public required UiNode Root { get; init; }

    public IReadOnlyList<ButtonNode>? BottomActions { get; init; }
}
