using DockCore.Sdk.Errors;
using DockCore.Sdk.Modules.Errors;

namespace DockCore.Tests.Fixtures.Modules;

/// <summary>Ошибка внешнего модуля с полем, которое SDK не должен пересылать.</summary>
[ErrorCode(code: "docker.container_not_found")]
internal sealed record ContainerNotFoundError : ModuleError
{
    /// <summary>Локальный идентификатор контейнера.</summary>
    public required string ContainerId { get; init; }

    /// <inheritdoc />
    public override string Message => "Container not found.";
}
