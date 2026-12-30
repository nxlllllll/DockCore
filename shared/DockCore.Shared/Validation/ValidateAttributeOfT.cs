namespace DockCore.Shared.Validation;

/// <summary>Проверяет запрос указанным валидатором перед вызовом метода.</summary>
[AttributeUsage(validOn: AttributeTargets.Method, Inherited = false)]
public sealed class ValidateAttribute<TValidator> : Attribute;
