using System.Text.Json;
using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Serialization;
using DockCore.Tests.Fixtures.Common;

namespace DockCore.Tests.Sdk.Serialization;

/// <summary>Проверяет строковый формат идентификаторов в JSON с настройками SDK.</summary>
public sealed class IdentifierJsonConverterTests
{
    private static readonly JsonSerializerOptions Options = DockCoreJsonConfigurator.CreateOptions();

    /// <summary>Узел и модуль передаются строками в формате D и с исходным регистром модуля.</summary>
    [Test]
    public async Task Identifiers_ShouldRoundTripAsStrings()
    {
        NodeId node = TestNode.Home;
        ModuleId module = new ModuleId(Value: "docker.compose");

        string nodeJson = JsonSerializer.Serialize(value: node, options: Options);
        string moduleJson = JsonSerializer.Serialize(value: module, options: Options);

        await Assert.That(value: nodeJson).IsEqualTo(expected: $"\"{TestNode.Id}\"");
        await Assert.That(value: moduleJson).IsEqualTo(expected: "\"docker.compose\"");
        await Assert.That(value: JsonSerializer.Deserialize<NodeId>(json: nodeJson, options: Options))
            .IsEqualTo(expected: node);
        await Assert.That(value: JsonSerializer.Deserialize<ModuleId>(json: moduleJson, options: Options))
            .IsEqualTo(expected: module);
    }

    /// <summary>Нарушения формата и правил идентификатора дают ошибку JSON с именем типа.</summary>
    [Test]
    [Arguments(values: "\"\"")]
    [Arguments(values: "\"   \"")]
    [Arguments(values: "42")]
    [Arguments(values: "true")]
    [Arguments(values: """{"value":"home-pc"}""")]
    public async Task Read_ShouldRejectInvalidIdentifiers(string json)
    {
        JsonException nodeError = Assert.Throws<JsonException>(
            action: () => JsonSerializer.Deserialize<NodeId>(json: json, options: Options)
        );
        JsonException moduleError = Assert.Throws<JsonException>(
            action: () => JsonSerializer.Deserialize<ModuleId>(json: json, options: Options)
        );

        await Assert.That(value: nodeError.Message).Contains(expected: nameof(NodeId));
        await Assert.That(value: moduleError.Message).Contains(expected: nameof(ModuleId));
    }

    /// <summary>Только для узла требуется непустой GUID.</summary>
    [Test]
    [Arguments(values: "\"home-pc\"")]
    [Arguments(values: "\"00000000-0000-0000-0000-000000000000\"")]
    public void NodeId_ShouldRejectNonGuidIdentifiers(string json)
        => Assert.Throws<JsonException>(action: () => JsonSerializer.Deserialize<NodeId>(json: json, options: Options));

    /// <summary>Повторная настройка оставляет один конвертер на каждый тип.</summary>
    [Test]
    public async Task Configure_ShouldRegisterEachIdentifierOnce()
    {
        JsonSerializerOptions options = DockCoreJsonConfigurator.CreateOptions();
        DockCoreJsonConfigurator.Configure(options: options);

        await Assert.That(value: options.Converters.Count(predicate: static item => item.Type == typeof(NodeId)))
            .IsEqualTo(expected: 1);
        await Assert.That(value: options.Converters.Count(predicate: static item => item.Type == typeof(ModuleId)))
            .IsEqualTo(expected: 1);
    }
}
