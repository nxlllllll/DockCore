namespace DockCore.Sdk.Sdui.Actions;

/// <summary>
/// Базовое полиморфное действие, вызываемое интерактивными SDUI-элементами.
/// Конкретные подтипы регистрируются автоматически через <see cref="Attributes.SduiActionAttribute"/>.
/// </summary>
public abstract record SduiAction;
