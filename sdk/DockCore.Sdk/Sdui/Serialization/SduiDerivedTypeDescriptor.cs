namespace DockCore.Sdk.Sdui.Serialization;

/// <summary>
/// Дескриптор обнаруженного полиморфного SDUI-подтипа
/// и его строкового JSON-дискриминатора.
/// </summary>
internal sealed record SduiDerivedTypeDescriptor(string Discriminator, Type Subtype);
