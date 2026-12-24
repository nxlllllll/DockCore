using System.Text.Json.Nodes;
using DockCore.Sdk.Identifiers;

namespace DockCore.Sdk.Modules.Models;

/// <summary>Контекст команды, переданной на выполнение в модуль.</summary>
public sealed record ModuleActionContext
{
    /// <summary>Идентификатор узла, на котором выполняется команда.</summary>
    public required NodeId NodeId { get; init; }

    /// <summary>Имя команды внутри модуля (например, <c>stack.stop</c>).</summary>
    public required string Command { get; init; }

    /// <summary>JSON-аргументы команды, если переданы.</summary>
    public JsonObject? Payload { get; init; }

    /// <summary>
    /// Текст подтверждения, введённый пользователем для опасных команд
    /// (соответствует <c>SduiConfirmation.RequireInput</c>).
    /// </summary>
    public string? ConfirmedInput { get; init; }
}
