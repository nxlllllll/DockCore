namespace DockCore.Sdk.Sdui.Attributes;

/// <summary>
/// Базовый атрибут полиморфного SDUI-типа,
/// задающий значение JSON-дискриминатора <c>"type"</c>.
/// </summary>
public abstract class SduiTypeAttribute : Attribute
{
    /// <summary>Создаёт атрибут с именем JSON-дискриминатора.</summary>
    protected SduiTypeAttribute(string typeName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(argument: typeName);
        TypeName = typeName;
    }

    /// <summary>Имя типа в JSON-контракте SDUI.</summary>
    public string TypeName { get; }
}
