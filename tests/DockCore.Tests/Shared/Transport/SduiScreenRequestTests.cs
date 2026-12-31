using System.Text.Json;
using DockCore.Sdk.Modules.Routing;
using DockCore.Shared;
using DockCore.Shared.Transport;
using DockCore.Tests.Fixtures.Common;

namespace DockCore.Tests.Shared.Transport;

/// <summary>Проверяет маршрут внутри запроса экрана с настройками транспорта.</summary>
public sealed class SduiScreenRequestTests
{
    private const string Target = "{\"nodeId\":\"" + TestNode.Id + "\",\"moduleId\":\"logs\"";
    private static readonly JsonSerializerOptions Options = new JsonSerializerOptions().AddDockCoreJsonContracts();

    /// <summary>Без пути и параметров открывается главный экран модуля.</summary>
    [Test]
    [Arguments(values: Target + "}")]
    [Arguments(values: Target + ""","route":{}}""")]
    [Arguments(values: Target + ""","route":{"query":{}}}""")]
    public async Task EmptyRoute_ShouldUseMainScreen(string json)
    {
        SduiScreenRequest request = Read(json: json);
        await Assert.That(value: ReferenceEquals(objA: request.Route, objB: ModuleRoute.Main)).IsTrue();
        await Assert.That(value: JsonSerializer.Serialize(value: request, options: Options))
            .IsEqualTo(expected: Target + ""","route":{}}""");
    }

    /// <summary>Параметры главного экрана сохраняются и без вложенного пути.</summary>
    [Test]
    public async Task MainScreen_ShouldKeepQueryWithoutSubPath()
    {
        const string Input = Target + ""","route":{"query":{"tail":"25"}}}""";
        SduiScreenRequest request = Read(json: Input);
        await Assert.That(value: request.Route).IsTypeOf<MainModuleRoute>();
        await Assert.That(value: request.Route.Query["tail"]).IsEqualTo(expected: "25");
        await Assert.That(value: JsonSerializer.Serialize(value: request, options: Options)).IsEqualTo(expected: Input);
    }

    /// <summary>Вложенный маршрут нормализуется, регистр ключей сохраняется.</summary>
    [Test]
    public async Task SubRoute_ShouldRoundTripNormalizedPathAndQuery()
    {
        const string Input = $$"""
            {"nodeId":"{{TestNode.Id}}","moduleId":"logs",
             "route":{"query":{"Tail":"50","tail":"25"},"subPath":"/jobs// worker/"}
            }
            """;
        SduiScreenRequest request = Read(json: Input);
        SubModuleRoute route = (SubModuleRoute)request.Route;
        await Assert.That(value: route.SubPath).IsEqualTo(expected: "jobs/worker");
        await Assert.That(value: route.Query["Tail"]).IsEqualTo(expected: "50");
        await Assert.That(value: route.Query["tail"]).IsEqualTo(expected: "25");

        string json = JsonSerializer.Serialize(value: request, options: Options);
        using JsonDocument document = JsonDocument.Parse(json: json);
        JsonElement written = document.RootElement.GetProperty(propertyName: "route");
        await Assert.That(value: written.EnumerateObject().Select(selector: static field => field.Name))
            .IsEquivalentTo(expected: ["subPath", "query"]);
        await Assert.That(value: written.GetProperty(propertyName: "subPath").GetString())
            .IsEqualTo(expected: "jobs/worker");
        await Assert.That(value: Read(json: json)).IsEqualTo(expected: request);
    }

    /// <summary>Пустые параметры и внутренние сегменты пути в JSON не попадают.</summary>
    [Test]
    public async Task SubRoute_ShouldOmitEmptyQuery()
    {
        const string Input = Target + ""","route":{"subPath":"jobs"}}""";
        SduiScreenRequest request = Read(json: Input);
        await Assert.That(value: JsonSerializer.Serialize(value: request, options: Options)).IsEqualTo(expected: Input);
    }

    /// <summary>При чтении действуют те же ограничения, что и при создании маршрута.</summary>
    [Test]
    [Arguments(values: Target + ""","route":{"subPath":"jobs/../private"}}""")]
    [Arguments(values: Target + ""","route":{"query":{"tail":null}}}""")]
    public void InvalidRoute_ShouldFailDuringParsing(string json)
        => Assert.Throws<ArgumentException>(action: () => Read(json: json));

    /// <summary>Обязательные поля и форма объекта маршрута проверяются сериализатором.</summary>
    [Test]
    [Arguments(values: $$"""{"nodeId":"{{TestNode.Id}}"}""")]
    [Arguments(values: """{"moduleId":"logs"}""")]
    [Arguments(values: """{"nodeId":null,"moduleId":"logs"}""")]
    [Arguments(values: $$"""{"nodeId":"{{TestNode.Id}}","moduleId":null}""")]
    [Arguments(values: """{"nodeId":" ","moduleId":"logs"}""")]
    [Arguments(values: $$"""{"nodeId":"{{TestNode.Id}}","moduleId":""}""")]
    [Arguments(values: Target + ""","route":null}""")]
    [Arguments(values: Target + ""","route":"jobs"}""")]
    public void MalformedRequest_ShouldFailAsInvalidJson(string json)
        => Assert.Throws<JsonException>(action: () => Read(json: json));

    private static SduiScreenRequest Read(string json)
        => JsonSerializer.Deserialize<SduiScreenRequest>(json: json, options: Options)
            ?? throw new InvalidOperationException(message: "Expected a screen request.");
}
