using DockCore.Sdk.Results;
using DockCore.Sdk.Serialization;

namespace DockCore.Shared.Results;

/// <summary>Узел зарегистрирован на текущем подключении.</summary>
[JsonMappedBy<NodeRegisteredContract>]
public sealed record NodeRegistered : ISuccessResult;
