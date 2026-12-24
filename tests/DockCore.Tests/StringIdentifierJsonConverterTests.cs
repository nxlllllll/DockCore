using System.Text.Json;
using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Serialization;

namespace DockCore.Tests;

/// <summary>Проверяет строковый формат идентификаторов в JSON с настройками SDK.</summary>
public sealed class StringIdentifierJsonConverterTests
{
    private static readonly JsonSerializerOptions Options = DockCoreJsonConfigurator.CreateOptions();

    /// <summary>Узел и модуль передаются строками с сохранением регистра.</summary>
    [Test]
    public async Task Identifiers_ShouldRoundTripAsStrings()
    {
        NodeId node = new NodeId(Value: "Home-PC");
        ModuleId module = new ModuleId(Value: "docker.compose");

        string nodeJson = JsonSerializer.Serialize(value: node, options: Options);
        string moduleJson = JsonSerializer.Serialize(value: module, options: Options);

        await Assert.That(value: nodeJson).IsEqualTo(expected: "\"Home-PC\"");
        await Assert.That(value: moduleJson).IsEqualTo(expected: "\"docker.compose\"");
        await Assert.That(value: JsonSerializer.Deserialize<NodeId>(json: nodeJson, options: Options))
            .IsEqualTo(expected: node);
        await Assert.That(value: JsonSerializer.Deserialize<ModuleId>(json: moduleJson, options: Options))
            .IsEqualTo(expected: module);
    }

    /// <summary>Нарушения формата и правил идентификатора дают ошибку JSON.</summary>
    [Test]
    [Arguments(values: "\"\"")]
    [Arguments(values: "\"   \"")]
    [Arguments(values: "42")]
    [Arguments(values: """{"value":"home-pc"}""")]
    public void Read_ShouldRejectInvalidIdentifiers(string json)
    {
        Assert.Throws<JsonException>(action: () => JsonSerializer.Deserialize<NodeId>(json: json, options: Options));
        Assert.Throws<JsonException>(action: () => JsonSerializer.Deserialize<ModuleId>(json: json, options: Options));
    }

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
