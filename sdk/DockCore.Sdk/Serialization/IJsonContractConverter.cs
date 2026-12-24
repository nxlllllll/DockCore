namespace DockCore.Sdk.Serialization;

/// <summary>Отличает конвертеры контрактов DockCore от явно заданных конвертеров модели.</summary>
internal interface IJsonContractConverter
{
    void DescribeVariantFields(JsonContractNames names);
}
