using DockCore.Sdk.Errors;
using DockCore.Sdk.Modules.Errors;

namespace DockCore.Tests.Fixtures.Modules;

/// <summary>Ошибка плагина с пустым или пробельным сообщением.</summary>
[ErrorCode(code: "test.blank_message")]
internal sealed record BlankMessageError : ModuleError
{
    internal BlankMessageError(string message)
        => Message = message;

    /// <inheritdoc />
    public override string Message { get; }
}
