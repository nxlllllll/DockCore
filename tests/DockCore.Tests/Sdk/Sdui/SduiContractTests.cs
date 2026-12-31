using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using DockCore.Sdk.Sdui.Actions;
using DockCore.Sdk.Sdui.Attributes;
using DockCore.Sdk.Sdui.Models;
using DockCore.Sdk.Sdui.Nodes;
using DockCore.Sdk.Sdui.Serialization;
using DockCore.Sdk.Serialization;
using DockCore.Tests.Infrastructure;

namespace DockCore.Tests.Sdk.Sdui;

/// <summary>
/// Проверяет совместимость моделей <c>DockCore.Sdk</c> с golden JSON-фикстурами
/// контракта в <c>contracts/sdui/v1/</c>.
/// </summary>
public sealed class SduiContractTests
{
    private static readonly JsonSerializerOptions SerializerOptions = DockCoreJsonConfigurator.CreateOptions();

    public static IEnumerable<string> RoundTripScreenFixtures() => [
        "nodes-screen.json",
        "diagnostics-screen.json",
        "module-screen.json",
        "incident-screen.json",
    ];

    /// <summary>Эталонные JSON-фикстуры экранов проходят round-trip с дискриминатором type на первом месте.</summary>
    [Test]
    [MethodDataSource(methodNameProvidingDataSource: nameof(RoundTripScreenFixtures))]
    public async Task GoldenScreenFixture_ShouldRoundTrip_WithTypeDiscriminatorFirst(string fileName)
    {
        string rawJson = await ReadContractFileAsync(fileName: fileName);

        SduiScreen? screen = JsonSerializer.Deserialize<SduiScreen>(json: rawJson, options: SerializerOptions);
        await Assert.That(value: screen).IsNotNull();

        string roundTrippedJson = JsonSerializer.Serialize(value: screen, options: SerializerOptions);
        await AssertJsonEqualAsync(expectedJson: rawJson, actualJson: roundTrippedJson);

        using JsonDocument document = JsonDocument.Parse(json: roundTrippedJson);
        foreach (JsonElement obj in EnumerateObjects(root: document.RootElement))
        {
            List<string> propertyNames = obj
                .EnumerateObject()
                .Select(selector: property => property.Name)
                .ToList();

            int discriminatorIndex = propertyNames.IndexOf(item: SduiTypeRegistry.DiscriminatorPropertyName);
            if (discriminatorIndex != -1)
                await Assert.That(value: discriminatorIndex).IsEqualTo(expected: 0);
        }
    }

    /// <summary>Эталонная JSON-фикстура запроса действия проходит round-trip без искажений.</summary>
    [Test]
    public async Task GoldenActionRequestFixture_ShouldRoundTrip()
    {
        string rawJson = await ReadContractFileAsync(fileName: "action-request.json");

        SduiActionRequest? request = JsonSerializer.Deserialize<SduiActionRequest>(
            json: rawJson,
            options: SerializerOptions
        );
        await Assert.That(value: request).IsNotNull();

        string roundTrippedJson = JsonSerializer.Serialize(value: request, options: SerializerOptions);
        await AssertJsonEqualAsync(expectedJson: rawJson, actualJson: roundTrippedJson);
    }

    /// <summary>Экран с неизвестным типом SDUI-узла отклоняется с JsonException на стороне .NET.</summary>
    [Test]
    public async Task GoldenUnknownNodeFallbackFixture_ShouldRejectUnknownNodes()
    {
        string rawJson = await ReadContractFileAsync(fileName: "unknown-node-fallback.json");

        Assert.Throws<JsonException>(action: () =>
            _ = JsonSerializer.Deserialize<SduiScreen>(json: rawJson, options: SerializerOptions)
        );
    }

    /// <summary>Эталонные фикстуры экранов покрывают все зарегистрированные типы узлов и действий SDUI.</summary>
    [Test]
    public async Task RoundTripScreenFixtures_ShouldCoverAllRegisteredNodeAndActionTypes()
    {
        HashSet<string> observedTypes = new HashSet<string>(comparer: StringComparer.Ordinal);
        foreach (string fileName in RoundTripScreenFixtures())
        {
            string rawJson = await ReadContractFileAsync(fileName: fileName);
            SduiScreen? screen = JsonSerializer.Deserialize<SduiScreen>(json: rawJson, options: SerializerOptions);
            await Assert.That(value: screen).IsNotNull();

            string roundTrippedJson = JsonSerializer.Serialize(value: screen, options: SerializerOptions);
            using JsonDocument document = JsonDocument.Parse(json: roundTrippedJson);

            foreach (JsonElement obj in EnumerateObjects(root: document.RootElement))
            {
                bool hasDiscriminator = obj.TryGetProperty(
                    propertyName: SduiTypeRegistry.DiscriminatorPropertyName,
                    value: out JsonElement typeProperty
                );
                if (hasDiscriminator && typeProperty.ValueKind == JsonValueKind.String)
                    observedTypes.Add(item: typeProperty.GetString()!);
            }
        }

        IEnumerable<JsonDerivedType> registeredTypes = SduiTypeRegistry
            .ResolveDerivedTypes<UiNode, SduiNodeAttribute>()
            .Concat(second: SduiTypeRegistry.ResolveDerivedTypes<SduiAction, SduiActionAttribute>());

        foreach (JsonDerivedType derivedType in registeredTypes)
        {
            string discriminator = (string)derivedType.TypeDiscriminator!;
            await Assert.That(value: observedTypes.Contains(item: discriminator)).IsTrue()
                .Because(message: $"Discriminator '{discriminator}' must be covered by round-tripped screen fixtures.");
        }
    }

    private static string GetContractsV1Directory() => Path.Combine(
        path1: RepositorySourceFiles.FindRepositoryRoot(),
        path2: "contracts",
        path3: "sdui",
        path4: "v1"
    );

    private static async Task<string> ReadContractFileAsync(string fileName) => await File.ReadAllTextAsync(
        path: Path.Combine(path1: GetContractsV1Directory(), path2: fileName),
        encoding: Encoding.UTF8
    );

    private static async Task AssertJsonEqualAsync(string expectedJson, string actualJson)
    {
        JsonNode? expectedNode = JsonNode.Parse(json: expectedJson);
        JsonNode? actualNode = JsonNode.Parse(json: actualJson);
        await Assert.That(value: JsonNode.DeepEquals(node1: expectedNode, node2: actualNode)).IsTrue();
    }

    private static IEnumerable<JsonElement> EnumerateObjects(JsonElement root)
    {
        Stack<JsonElement> pending = new Stack<JsonElement>();
        pending.Push(item: root);

        while (pending.Count > 0)
        {
            JsonElement current = pending.Pop();
            switch (current.ValueKind)
            {
                case JsonValueKind.Object:
                    yield return current;
                    foreach (JsonProperty property in current.EnumerateObject())
                        pending.Push(item: property.Value);

                    break;

                case JsonValueKind.Array:
                    foreach (JsonElement item in current.EnumerateArray())
                        pending.Push(item: item);

                    break;
            }
        }
    }
}
