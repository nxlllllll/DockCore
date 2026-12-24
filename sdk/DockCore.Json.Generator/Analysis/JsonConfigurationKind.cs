namespace DockCore.Json.Generator.Analysis;

internal enum JsonConfigurationKind
{
    /// <summary>Самостоятельный контракт.</summary>
    Contract,

    /// <summary>Набор полей для включения в контракт.</summary>
    Fragment,

    /// <summary>Дополнительные варианты открытого контракта.</summary>
    Extension,
}
