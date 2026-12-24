using DockCore.Sdk.Modules;

namespace DockCore.Agent.Modules;

/// <summary>Публичное имя операции для заданного типа запроса.</summary>
internal sealed record ModuleOperation<TRequest>(string Name) where TRequest : IModuleRequest;
