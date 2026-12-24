using DockCore.Sdk.Modules;

namespace DockCore.Agent.Modules;

/// <summary>Запрос и найденный для него модуль.</summary>
internal sealed record ModuleCall<TRequest>(
    TRequest Request,
    IDockModule Module
) where TRequest : IModuleRequest;
