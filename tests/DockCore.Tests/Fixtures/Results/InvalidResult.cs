using DockCore.Sdk.Results;

namespace DockCore.Tests.Fixtures.Results;

internal union InvalidResult(string, AmbiguousCase) : IResult;
