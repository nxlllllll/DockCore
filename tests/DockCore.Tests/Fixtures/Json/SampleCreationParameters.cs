using DockCore.Sdk.Creation;

namespace DockCore.Tests.Fixtures.Json;

internal sealed class SampleCreationParameters : CreationParameters<string>
{
    public override TValue Get<TValue>(string name) => name switch
    {
        "Count" => GetValue<int, TValue>(name: name, value: 7),
        "Size" => GetValue<int?, TValue>(name: name, value: null),
        "Title" => GetValue<string?, TValue>(name: name, value: null),
        "Item" => GetValue<object, TValue>(name: name, value: "text"),
        _ => throw CreateUnknownParameterException(name: name),
    };
}
