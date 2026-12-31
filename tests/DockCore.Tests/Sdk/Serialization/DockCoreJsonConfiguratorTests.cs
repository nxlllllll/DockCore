using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using DockCore.Sdk.Modules.Enums;
using DockCore.Sdk.Sdui.Attributes;
using DockCore.Sdk.Sdui.Enums;
using DockCore.Sdk.Sdui.Nodes;
using DockCore.Sdk.Sdui.Serialization;
using DockCore.Sdk.Serialization;
using DockCore.Tests.Fixtures.Sdui;

namespace DockCore.Tests.Sdk.Serialization;

/// <summary>
/// Проверяет fail-fast валидацию и идемпотентность
/// <see cref="DockCoreJsonConfigurator"/>.
/// </summary>
public sealed class DockCoreJsonConfiguratorTests
{
    /// <summary>Дублирующийся дискриминатор у наследников SDUI вызывает InvalidOperationException.</summary>
    [Test]
    public void ResolveDerivedTypes_ShouldThrow_OnDuplicateDiscriminator()
    {
        Type[] candidates = [typeof(DuplicateFirstNode), typeof(DuplicateSecondNode)];

        Assert.Throws<InvalidOperationException>(action: () =>
            SduiTypeRegistry.ResolveDerivedTypes<TestBaseNode, SduiNodeAttribute>(candidateTypes: candidates)
        );
    }

    /// <summary>Отсутствие атрибута дискриминатора на наследнике SDUI вызывает InvalidOperationException.</summary>
    [Test]
    public void ResolveDerivedTypes_ShouldThrow_OnMissingAttribute()
    {
        Type[] candidates = [typeof(MissingAttributeNode)];

        Assert.Throws<InvalidOperationException>(action: () =>
            SduiTypeRegistry.ResolveDerivedTypes<TestBaseNode, SduiNodeAttribute>(candidateTypes: candidates)
        );
    }

    /// <summary>Незапечатанный наследник SDUI отклоняется с InvalidOperationException.</summary>
    [Test]
    public void ResolveDerivedTypes_ShouldThrow_OnUnsealedSubtype()
    {
        Type[] candidates = [typeof(UnsealedNode)];

        Assert.Throws<InvalidOperationException>(action: () =>
            SduiTypeRegistry.ResolveDerivedTypes<TestBaseNode, SduiNodeAttribute>(candidateTypes: candidates)
        );
    }

    /// <summary>Ручной JsonDerivedType на базовом типе SDUI отклоняется с InvalidOperationException.</summary>
    [Test]
    public void ResolveDerivedTypes_ShouldThrow_WhenBaseTypeHasJsonDerivedType()
    {
        Type[] candidates = [typeof(ForbiddenChildNode)];

        Assert.Throws<InvalidOperationException>(action: () =>
            SduiTypeRegistry.ResolveDerivedTypes<ForbiddenBaseWithDerivedAttr, SduiNodeAttribute>(
                candidateTypes: candidates
            )
        );
    }

    /// <summary>Повторный вызов Configure не дублирует конвертеры и резолверы.</summary>
    [Test]
    public async Task Configure_ShouldBeIdempotent()
    {
        JsonSerializerOptions options = new JsonSerializerOptions();

        DockCoreJsonConfigurator.Configure(options: options);
        DockCoreJsonConfigurator.Configure(options: options);

        await AssertEnumConvertersAsync(options: options);
        int versionConverterCount = options.Converters.OfType<SduiContractVersionJsonConverter>().Count();
        await Assert.That(value: versionConverterCount).IsEqualTo(expected: 1);
        await Assert.That(value: options.RespectNullableAnnotations).IsTrue();
        await Assert.That(value: options.TypeInfoResolverChain.Count).IsEqualTo(expected: 2);
    }

    /// <summary>Configure заменяет стандартный JsonStringEnumConverter на строгую camelCase-политику без чисел.</summary>
    [Test]
    public async Task Configure_ShouldReplacePreExistingEnumConverter_WithCamelCaseNonIntegerPolicy()
    {
        JsonSerializerOptions options = new JsonSerializerOptions();
        options.Converters.Add(item: new JsonStringEnumConverter());

        DockCoreJsonConfigurator.Configure(options: options);

        await AssertEnumConvertersAsync(options: options);

        string serialized = JsonSerializer.Serialize(value: SduiTone.Ok, options: options);
        await Assert.That(value: serialized).IsEqualTo(expected: "\"ok\"");

        Assert.Throws<JsonException>(action: () =>
            _ = JsonSerializer.Deserialize<SduiTone>(json: "0", options: options)
        );
    }

    private static async Task AssertEnumConvertersAsync(JsonSerializerOptions options)
    {
        await Assert.That(value: options.Converters.OfType<JsonStringEnumConverter>()).IsEmpty();
        foreach (Type type in new[] { typeof(SduiTone), typeof(ModulePlatforms) })
        {
            int count = options.Converters.Count(predicate: converter => converter.CanConvert(typeToConvert: type));
            await Assert.That(value: count).IsEqualTo(expected: 1);
        }
    }

    /// <summary>Configure идемпотентно сохраняет пользовательскую цепочку TypeInfoResolverChain.</summary>
    [Test]
    public async Task Configure_ShouldPreserveTypeInfoResolverChain_Idempotently()
    {
        DefaultJsonTypeInfoResolver fallbackResolver = new DefaultJsonTypeInfoResolver();
        DelegatingTypeInfoResolver customResolver = new DelegatingTypeInfoResolver(
            inner: new DefaultJsonTypeInfoResolver()
        );

        JsonSerializerOptions options = new JsonSerializerOptions();
        options.TypeInfoResolverChain.Add(item: customResolver);
        options.TypeInfoResolverChain.Add(item: fallbackResolver);

        DockCoreJsonConfigurator.Configure(options: options);
        DockCoreJsonConfigurator.Configure(options: options);

        await Assert.That(value: options.TypeInfoResolverChain.Count).IsEqualTo(expected: 3);
        await Assert.That(value: ReferenceEquals(objA: options.TypeInfoResolverChain[1], objB: customResolver))
            .IsTrue();
        await Assert.That(value: ReferenceEquals(objA: options.TypeInfoResolverChain[2], objB: fallbackResolver))
            .IsTrue();

        string json = JsonSerializer.Serialize<UiNode>(
            value: new BadgeNode { Label = "Healthy", Tone = SduiTone.Ok, ShowDot = true },
            options: options
        );
        UiNode? roundTripped = JsonSerializer.Deserialize<UiNode>(json: json, options: options);
        await Assert.That(value: roundTripped).IsTypeOf<BadgeNode>();
    }
}
