namespace DockCore.Json.Generator.Models;

internal enum JsonCreationKind
{
    Parameterless,
    UnknownHandler,
    Parameters,
    TypedFields,
    Initializer,
    SelfFactory,
}
