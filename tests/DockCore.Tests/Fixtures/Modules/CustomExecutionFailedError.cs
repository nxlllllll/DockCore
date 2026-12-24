using DockCore.Sdk.Errors;
using DockCore.Sdk.Modules.Errors;

namespace DockCore.Tests.Fixtures.Modules;

/// <summary>Плагин переопределяет код, унаследованный от встроенной ошибки.</summary>
[ErrorCode(code: "plugin.execution")]
internal sealed record CustomExecutionFailedError : ExecutionFailedError
{
    /// <inheritdoc />
    public override string Message => "Plugin failed.";
}
