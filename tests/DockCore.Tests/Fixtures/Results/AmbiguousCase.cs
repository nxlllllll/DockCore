using DockCore.Sdk.Results;

namespace DockCore.Tests.Fixtures.Results;

internal sealed record AmbiguousCase : ISuccessResult, IFaultedResult
{
    /// <inheritdoc />
    public string Code => "ambiguous";

    /// <inheritdoc />
    public string Message => "Both markers.";
}
