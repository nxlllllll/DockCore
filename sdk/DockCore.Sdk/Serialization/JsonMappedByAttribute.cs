namespace DockCore.Sdk.Serialization;

/// <summary>Указывает на описание JSON модели для навигации по коду.</summary>
/// <remarks>Не участвует в выборе или регистрации конвертера.</remarks>
[AttributeUsage(
    validOn: AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Interface,
    Inherited = false
)]
public sealed class JsonMappedByAttribute<TContract> : Attribute;
