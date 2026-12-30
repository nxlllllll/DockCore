namespace DockCore.Shared.Validation;

/// <summary>Проверяет запрос единственным подходящим валидатором из сборки метода.</summary>
[AttributeUsage(validOn: AttributeTargets.Method, Inherited = false)]
public sealed class ValidateAttribute : Attribute;
