using DockCore.Sdk.Identifiers;

namespace DockCore.Tests.Fixtures.Common;

/// <summary>Постоянные идентификаторы тестового узла SDUI и другого узла.</summary>
internal static class TestNode
{
    internal const string Id = "019b4cf0-2a55-7000-8000-0123456789ab";
    internal const string OtherId = "019b4cf0-2a55-7000-8000-0123456789ac";
    internal const string Token = "v1." + Id + ".0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    internal static NodeId Home { get; } = NodeId.Parse(value: Id);
    internal static NodeId Other { get; } = NodeId.Parse(value: OtherId);
}
