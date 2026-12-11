namespace DockCore.Sdk.Sdui.Nodes;

/// <summary>
/// Базовая полиморфная нода Server-Driven UI.
/// Конкретные подтипы регистрируются автоматически через <see cref="Attributes.SduiNodeAttribute"/>.
/// </summary>
public abstract record UiNode;
