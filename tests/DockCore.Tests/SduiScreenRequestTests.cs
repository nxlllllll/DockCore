using System.Text.Json;
using DockCore.Sdk.Modules.Routing;
using DockCore.Shared;
using DockCore.Shared.Transport;

namespace DockCore.Tests;

/// <summary>Проверяет маршрут внутри запроса экрана с настройками транспорта.</summary>
public sealed class SduiScreenRequestTests
{
    private static readonly JsonSerializerOptions Options = new JsonSerializerOptions().AddDockCoreJsonContracts();

    /// <summary>Без пути и параметров открывается главный экран модуля.</summary>
    [Test]
    [Arguments(values: """{"nodeId":"pc","moduleId":"logs"}""")]
    [Arguments(values: """{"nodeId":"pc","moduleId":"logs","route":{}}""")]
    [Arguments(values: """{"nodeId":"pc","moduleId":"logs","route":{"query":{}}}""")]
    public async Task EmptyRoute_ShouldUseMainScreen(string json)
    {
        SduiScreenRequest request = Read(json: json);
        await Assert.That(value: ReferenceEquals(objA: request.Route, objB: ModuleRoute.Main)).IsTrue();
        await Assert.That(value: JsonSerializer.Serialize(value: request, options: Options))
            .IsEqualTo(expected: """{"nodeId":"pc","moduleId":"logs","route":{}}""");
    }

    /// <summary>Параметры главного экрана сохраняются и без вложенного пути.</summary>
    [Test]
    public async Task MainScreen_ShouldKeepQueryWithoutSubPath()
    {
        const string Input = """{"nodeId":"pc","moduleId":"logs","route":{"query":{"tail":"25"}}}""";
        SduiScreenRequest request = Read(json: Input);
        await Assert.That(value: request.Route).IsTypeOf<MainModuleRoute>();
        await Assert.That(value: request.Route.Query["tail"]).IsEqualTo(expected: "25");
        await Assert.That(value: JsonSerializer.Serialize(value: request, options: Options)).IsEqualTo(expected: Input);
    }

    /// <summary>Вложенный маршрут нормализуется, регистр ключей сохраняется.</summary>
    [Test]
    public async Task SubRoute_ShouldRoundTripNormalizedPathAndQuery()
    {
        const string Input = """
            {"nodeId":"pc","moduleId":"logs","route":{"query":{"Tail":"50","tail":"25"},"subPath":"/jobs// worker/"}}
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
        const string Input = """{"nodeId":"pc","moduleId":"logs","route":{"subPath":"jobs"}}""";
        SduiScreenRequest request = Read(json: Input);
        await Assert.That(value: JsonSerializer.Serialize(value: request, options: Options)).IsEqualTo(expected: Input);
    }

    /// <summary>При чтении действуют те же ограничения, что и при создании маршрута.</summary>
    [Test]
    [Arguments(values: """{"nodeId":"pc","moduleId":"logs","route":{"subPath":"jobs/../private"}}""")]
    [Arguments(values: """{"nodeId":"pc","moduleId":"logs","route":{"query":{"tail":null}}}""")]
    public void InvalidRoute_ShouldFailDuringParsing(string json)
        => Assert.Throws<ArgumentException>(action: () => Read(json: json));

    /// <summary>Обязательные поля и форма объекта маршрута проверяются сериализатором.</summary>
    [Test]
    [Arguments(values: """{"nodeId":"pc"}""")]
    [Arguments(values: """{"moduleId":"logs"}""")]
    [Arguments(values: """{"nodeId":null,"moduleId":"logs"}""")]
    [Arguments(values: """{"nodeId":"pc","moduleId":null}""")]
    [Arguments(values: """{"nodeId":" ","moduleId":"logs"}""")]
    [Arguments(values: """{"nodeId":"pc","moduleId":""}""")]
    [Arguments(values: """{"nodeId":"pc","moduleId":"logs","route":null}""")]
    [Arguments(values: """{"nodeId":"pc","moduleId":"logs","route":"jobs"}""")]
    public void MalformedRequest_ShouldFailAsInvalidJson(string json)
        => Assert.Throws<JsonException>(action: () => Read(json: json));

    private static SduiScreenRequest Read(string json)
        => JsonSerializer.Deserialize<SduiScreenRequest>(json: json, options: Options)
            ?? throw new InvalidOperationException(message: "Expected a screen request.");
}
