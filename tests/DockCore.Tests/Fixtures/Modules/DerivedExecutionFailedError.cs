using DockCore.Sdk.Modules.Errors;

namespace DockCore.Tests.Fixtures.Modules;

/// <summary>Расширение стандартной ошибки без собственного кода.</summary>
internal sealed record DerivedExecutionFailedError : ExecutionFailedError
{
    /// <summary>Локальные данные плагина для диагностики.</summary>
    public required string LocalDetails { get; init; }
}
