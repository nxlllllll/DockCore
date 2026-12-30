using DockCore.Sdk.Modules.Results;
using DockCore.Sdk.Results;
using DockCore.Shared.Errors;
using DockCore.Shared.Results;

namespace DockCore.Tests.Fixtures.Results;

/// <summary>Объединение с двумя вариантами успеха и двумя вариантами отказа.</summary>
internal union FlowResult(
    ModuleActionSuccessResult,
    NodeRegistered,
    NodeOfflineError,
    AlreadyRegisteredError
) : IResult;
