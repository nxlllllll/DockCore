namespace DockCore.Shared.Transport;

/// <summary>Поле и значения дискриминатора ответа агента в JSON.</summary>
public static class AgentResponseTypes
{
    /// <summary>Имя поля с типом ответа.</summary>
    public const string PropertyName = "type";

    /// <summary>Успешное выполнение.</summary>
    public const string Success = "success";

    /// <summary>Ошибка выполнения.</summary>
    public const string Error = "error";
}
