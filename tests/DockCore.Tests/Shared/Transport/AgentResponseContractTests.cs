using System.Text.Json;
using DockCore.Sdk.Modules.Errors;
using DockCore.Sdk.Modules.Results;
using DockCore.Shared;
using DockCore.Shared.Transport;
using DockCore.Tests.Fixtures.Modules;
using DockCore.Tests.Infrastructure;

namespace DockCore.Tests.Shared.Transport;

/// <summary>Проверяет плоский JSON ответа агента с настройками транспорта.</summary>
public sealed class AgentResponseContractTests
{
    private static readonly JsonSerializerOptions Options = new JsonSerializerOptions().AddDockCoreJsonContracts();

    /// <summary>Сериализатор сам отклоняет null вместо ответа.</summary>
    [Test]
    public void NullResponse_ShouldFailOnReadAndWrite()
    {
        Assert.Throws<JsonException>(action: () =>
            JsonSerializer.Deserialize<AgentResponse>(json: "null", options: Options));
        Assert.Throws<JsonException>(action: () =>
            JsonSerializer.Serialize<AgentResponse?>(value: null, options: Options));
    }

    /// <summary>В массиве ответов каждый элемент должен быть объектом.</summary>
    [Test]
    public void NullResponseInArray_ShouldFailOnReadAndWrite()
    {
        Assert.Throws<JsonException>(action: () =>
            JsonSerializer.Deserialize<AgentResponse?[]>(json: "[null]", options: Options));
        Assert.Throws<JsonException>(action: () =>
            JsonSerializer.Serialize<AgentResponse?[]>(value: [null], options: Options));
    }

    /// <summary>Успешный ответ читается даже при дискриминаторе type после screen и сохраняет SDUI-дерево.</summary>
    [Test]
    [Arguments(values: "diagnostics-screen.json")]
    [Arguments(values: "module-screen.json")]
    public async Task Success_ShouldReadTypeAfterTheScreenAndKeepSdui(string fileName)
    {
        string path = Path.Combine(
            paths: [RepositorySourceFiles.FindRepositoryRoot(), "contracts", "sdui", "v1", fileName]
        );
        string screen = await File.ReadAllTextAsync(path: path);
        string json = "{\"screen\":" + screen + ",\"type\":\"success\"}";
        AgentResponse response = Read(json: json);
        ModuleActionSuccessResult success = (ModuleActionSuccessResult)response.Result;
        await Assert.That(value: success.Message).IsNull();

        JsonElement withoutMessage = JsonSerializer.SerializeToElement(value: response, options: Options);
        await Assert.That(value: Names(json: withoutMessage)).IsEquivalentTo(expected: ["type", "screen"]);
        await Assert.That(value: withoutMessage.GetProperty(propertyName: "type").GetString()).IsEqualTo(
            expected: "success");
        using JsonDocument document = JsonDocument.Parse(json: screen);
        await Assert.That(value: JsonElement.DeepEquals(
            element1: document.RootElement, element2: withoutMessage.GetProperty(propertyName: "screen"))).IsTrue();

        AgentResponse withMessage = new AgentResponse(result: ModuleActionResult.Success(
            screen: success.Screen, message: "done"));
        string written = JsonSerializer.Serialize(value: withMessage, options: Options);
        ModuleActionSuccessResult restored = (ModuleActionSuccessResult)Read(json: written).Result;
        await Assert.That(value: restored.Message).IsEqualTo(expected: "done");
    }

    /// <summary>Известная ошибка расплющивается в корень ответа без исключения и локальных деталей.</summary>
    [Test]
    public async Task Failure_ShouldFlattenKnownErrorWithoutExceptionOrLocalDetails()
    {
        AgentResponse response = new AgentResponse(result: ModuleActionResult.ExecutionFailed(
            operation: "sync", reason: "offline", exception: new InvalidOperationException(message: "private")));
        JsonElement json = JsonSerializer.SerializeToElement(value: response, options: Options);
        await Assert.That(value: Names(json: json))
            .IsEquivalentTo(expected: ["type", "code", "message", "operation", "reason"]);
        await Assert.That(value: json.GetProperty(propertyName: "type").GetString()).IsEqualTo(expected: "error");
        await Assert.That(value: json.GetProperty(propertyName: "code").GetString())
            .IsEqualTo(expected: "execution_failed");
        await Assert.That(value: json.GetRawText()).DoesNotContain(expected: "private");

        ModuleActionFailedResult failed = (ModuleActionFailedResult)Read(json: json.GetRawText()).Result;
        await Assert.That(value: failed.Error)
            .IsEqualTo(expected: new ExecutionFailedError { Operation = "sync", Reason = "offline" });
        await Assert.That(value: failed.Exception).IsNull();
    }

    /// <summary>Ошибка подтверждения не сериализует введённое пользователем значение.</summary>
    [Test]
    public async Task ConfirmationFailure_ShouldDiscardTheProvidedInput()
    {
        AgentResponse response = new AgentResponse(result: ModuleActionResult.ConfirmationRequired(
            requiredInput: "confirm", providedInput: "private"));
        string json = JsonSerializer.Serialize(value: response, options: Options);
        await Assert.That(value: json).DoesNotContain(expected: "private");
        ModuleActionFailedResult failed = (ModuleActionFailedResult)Read(json: json).Result;
        await Assert.That(value: failed.Error)
            .IsEqualTo(expected: new ConfirmationRequiredError { RequiredInput = "confirm" });
        await Assert.That(value: failed.Message).IsEqualTo(expected: failed.Error.Message);
    }

    /// <summary>Пользовательская ошибка плагина передаёт только публичные поля code и message.</summary>
    [Test]
    public async Task PluginFailure_ShouldExposeOnlyPublicFields()
    {
        ContainerNotFoundError error = new ContainerNotFoundError { ContainerId = "private" };
        AgentResponse response = new AgentResponse(result: ModuleActionResult.Failure(error: error));
        JsonElement json = JsonSerializer.SerializeToElement(value: response, options: Options);
        await Assert.That(value: Names(json: json)).IsEquivalentTo(expected: ["type", "code", "message"]);
        await Assert.That(value: json.GetRawText()).DoesNotContain(expected: "private");
        ModuleActionFailedResult failed = (ModuleActionFailedResult)Read(json: json.GetRawText()).Result;
        await Assert.That(value: failed.Error).IsTypeOf<ModuleError>();
        await Assert.That(value: failed.Error.Code).IsEqualTo(expected: error.Code);
        await Assert.That(value: failed.Error.Message).IsEqualTo(expected: error.Message);
    }

    /// <summary>Неизвестный код ошибки сохраняет исходный регистр и отбрасывает лишние поля.</summary>
    [Test]
    public async Task UnknownCode_ShouldPreserveCaseAndDiscardExtraFields()
    {
        const string Input = """{"code":"New.Error","message":"try again","debug":"secret","type":"error"}""";
        string json = JsonSerializer.Serialize(value: Read(json: Input), options: Options);
        await Assert.That(value: json).IsEqualTo(
            expected: """{"type":"error","code":"New.Error","message":"try again"}""");
    }

    /// <summary>Неизвестный тип ответа выбрасывает UnknownResponseTypeException с исходным значением.</summary>
    [Test]
    public async Task UnknownType_ShouldKeepTheOriginalValue()
    {
        UnknownResponseTypeException error = Assert.Throws<UnknownResponseTypeException>(action: () =>
            Read(json: """{"type":"Future.Result","code":"unknown"}"""));
        await Assert.That(value: error.ResponseType).IsEqualTo(expected: "Future.Result");
    }

    /// <summary>Некорректная структура JSON-ответа отклоняется с JsonException.</summary>
    [Test]
    [Arguments(values: "[]")]
    [Arguments(values: "{}")]
    [Arguments(values: """{"type":3}""")]
    [Arguments(values: """{"type":""}""")]
    [Arguments(values: """{"type":"success","screen":null}""")]
    [Arguments(values: """{"type":"error","message":"failed"}""")]
    [Arguments(values: """{"type":"error","code":"future"}""")]
    [Arguments(values: """{"type":"error","code":"invalid_payload","message":"missing reason"}""")]
    public void MalformedResponse_ShouldFailAsInvalidJson(string json)
    {
        Assert.Throws<JsonException>(action: () => Read(json: json));
    }

    private static AgentResponse Read(string json)
        => JsonSerializer.Deserialize<AgentResponse>(json: json, options: Options)
            ?? throw new InvalidOperationException(message: "Expected a response.");

    private static string[] Names(JsonElement json)
        => json.EnumerateObject().Select(selector: static property => property.Name).ToArray();
}
