namespace DockCore.Sdk.Results;

/// <summary>Для полученного варианта не нашлось обработчика.</summary>
/// <remarks>Сохраняет тип без вывода пользовательских данных.</remarks>
public sealed class UnmatchedResultException(Type type)
    : InvalidOperationException(message: $"Unhandled result case: {type.Name}.")
{
    /// <summary>Тип необработанного исхода.</summary>
    public Type CaseType { get; } = type;
}
