using System.Collections.Frozen;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using DockCore.Sdk.Sdui.Actions;
using DockCore.Sdk.Sdui.Attributes;
using DockCore.Sdk.Sdui.Nodes;

namespace DockCore.Sdk.Sdui.Serialization;

/// <summary>
/// Резолвер метаданных JSON, добавляющий полиморфизм SDUI для
/// <see cref="UiNode"/> и <see cref="SduiAction"/> в цепочку
/// <see cref="JsonSerializerOptions.TypeInfoResolverChain"/>.
/// </summary>
internal sealed class SduiTypeInfoResolver : IJsonTypeInfoResolver
{
    private static readonly FrozenDictionary<Type, IReadOnlyList<JsonDerivedType>> Registry =
        new Dictionary<Type, IReadOnlyList<JsonDerivedType>>
        {
            [key: typeof(UiNode)] = SduiJsonConfigurator.ResolveDerivedTypes<UiNode, SduiNodeAttribute>(),
            [key: typeof(SduiAction)] = SduiJsonConfigurator.ResolveDerivedTypes<SduiAction, SduiActionAttribute>(),
        }.ToFrozenDictionary();

    private static readonly DefaultJsonTypeInfoResolver BaseResolver = new DefaultJsonTypeInfoResolver
    {
        Modifiers = { ApplyPolymorphism },
    };

    internal static readonly SduiTypeInfoResolver Instance = new SduiTypeInfoResolver();

    private SduiTypeInfoResolver()
    { }

    public JsonTypeInfo? GetTypeInfo(Type type, JsonSerializerOptions options)
    {
        if (!Registry.ContainsKey(key: type))
            return null;

        return BaseResolver.GetTypeInfo(type: type, options: options);
    }

    private static void ApplyPolymorphism(JsonTypeInfo typeInfo)
    {
        if (!Registry.TryGetValue(key: typeInfo.Type, value: out IReadOnlyList<JsonDerivedType>? derivedTypes))
            return;

        JsonPolymorphismOptions polymorphismOptions = new JsonPolymorphismOptions
        {
            TypeDiscriminatorPropertyName = SduiJsonConfigurator.DiscriminatorPropertyName,
            IgnoreUnrecognizedTypeDiscriminators = false,
            UnknownDerivedTypeHandling = JsonUnknownDerivedTypeHandling.FailSerialization,
        };

        foreach (JsonDerivedType derivedType in derivedTypes)
            polymorphismOptions.DerivedTypes.Add(item: derivedType);

        typeInfo.PolymorphismOptions = polymorphismOptions;
    }
}
