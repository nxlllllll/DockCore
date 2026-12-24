using DockCore.Sdk.Modules.Results;
using DockCore.Sdk.Serialization;

namespace DockCore.Shared.Transport;

/// <summary>Ответ агента на запрос экрана или выполнение команды.</summary>
/// <remarks>Используйте настройки сериализации из AddDockCoreJsonContracts().</remarks>
[JsonMappedBy<AgentResponseContract>]
public sealed class AgentResponse
{
    /// <summary>Создаёт ответ из результата модуля.</summary>
    public AgentResponse(ModuleActionResult result)
    {
        ArgumentNullException.ThrowIfNull(argument: result);
        Result = result;
    }

    /// <summary>Результат модуля. Локальная диагностика остаётся на стороне агента.</summary>
    public ModuleActionResult Result { get; }
}
