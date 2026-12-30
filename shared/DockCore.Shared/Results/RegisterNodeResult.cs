using DockCore.Sdk.Results;
using DockCore.Shared.Errors;

namespace DockCore.Shared.Results;

/// <summary>Подтверждение регистрации узла или отказ, включая неизвестный агенту код.</summary>
public union RegisterNodeResult(NodeRegistered, OperationError) : IResult;
