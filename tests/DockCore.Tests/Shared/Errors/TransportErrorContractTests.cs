using System.Text.Json;
using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Modules.Errors;
using DockCore.Sdk.Modules.Results;
using DockCore.Sdk.Serialization;
using DockCore.Shared;
using DockCore.Shared.Transport;
using DockCore.Shared.Transport.Errors;
using DockCore.Tests.Fixtures.Common;

namespace DockCore.Tests.Shared.Errors;

/// <summary>Проверяет ошибки маршрутизации в ответах агента и отдельных результатах.</summary>
public sealed class TransportErrorContractTests
{
    private static readonly JsonSerializerOptions Options = new JsonSerializerOptions().AddDockCoreJsonContracts();

    /// <summary>Ошибки маршрутизации с идентификаторами из запроса.</summary>
    public static IEnumerable<ModuleError> RoutingErrors()
        => [
            new NodeMismatchError { NodeId = TestNode.Home },
            new ModuleNotFoundError { ModuleId = new ModuleId(Value: "Docker.Compose") },
            new ModuleUnavailableError
            {
                ModuleId = new ModuleId(Value: "Docker.Compose"),
                State = ModuleState.Faulted,
            },
        ];

    /// <summary>Ответ содержит только запрошенный узел, без фактического имени машины.</summary>
    [Test]
    public async Task NodeMismatch_ShouldKeepOnlyRequestedNode()
    {
        const string Input = $$"""
            {"nodeId":"{{TestNode.Id}}","actualNodeId":"private","message":"forged",
             "code":"NODE_MISMATCH","type":"error"}
            """;
        AgentResponse? response = JsonSerializer.Deserialize<AgentResponse>(json: Input, options: Options);
        ModuleActionFailedResult failed = (ModuleActionFailedResult)response!.Result;
        await Assert.That(value: failed.Error)
            .IsEqualTo(expected: new NodeMismatchError { NodeId = TestNode.Home });
        string json = JsonSerializer.Serialize(value: response, options: Options);
        await Assert.That(value: json).IsEqualTo(expected:
            """{"type":"error","code":"node_mismatch","message":"Request targets another node.",""" +
            "\"nodeId\":\"" + TestNode.Id + "\"}");
    }

    /// <summary>Код и идентификатор модуля достаточны для восстановления сообщения.</summary>
    [Test]
    public async Task ModuleNotFound_ShouldKeepOnlyRequestedModule()
    {
        const string Input = """
            {"type":"error","nodeId":"private","code":"MODULE_NOT_FOUND","moduleId":"Docker.Compose"}
            """;
        AgentResponse? response = JsonSerializer.Deserialize<AgentResponse>(json: Input, options: Options);
        ModuleActionFailedResult failed = (ModuleActionFailedResult)response!.Result;
        await Assert.That(value: failed.Error)
            .IsEqualTo(expected: new ModuleNotFoundError { ModuleId = new ModuleId(Value: "Docker.Compose") });
        string json = JsonSerializer.Serialize(value: response, options: Options);
        await Assert.That(value: json).IsEqualTo(expected:
            """{"type":"error","code":"module_not_found","message":"Module not found.","moduleId":"Docker.Compose"}""");
    }

    /// <summary>При отказе передаётся состояние модуля без локальной причины сбоя.</summary>
    [Test]
    public async Task ModuleUnavailable_ShouldKeepOnlyModuleAndState()
    {
        const string Input = """
            {"type":"error","code":"module_unavailable","moduleId":"test","state":"stopping","reason":"private"}
            """;
        AgentResponse? response = JsonSerializer.Deserialize<AgentResponse>(json: Input, options: Options);
        ModuleActionFailedResult failed = (ModuleActionFailedResult)response!.Result;
        await Assert.That(value: failed.Error).IsEqualTo(expected: new ModuleUnavailableError
        {
            ModuleId = new ModuleId(Value: "test"),
            State = ModuleState.Stopping,
        });
        string json = JsonSerializer.Serialize(value: response, options: Options);
        await Assert.That(value: json).IsEqualTo(expected:
            """{"type":"error","code":"module_unavailable","message":"Module is unavailable.",""" +
            "\"moduleId\":\"test\",\"state\":\"stopping\"}");
    }

    /// <summary>Отдельный результат содержит ту же ошибку во вложенном объекте error.</summary>
    [Test]
    [MethodDataSource(methodNameProvidingDataSource: nameof(RoutingErrors))]
    public async Task StandaloneFailure_ShouldKeepNestedError(ModuleError error)
    {
        ModuleActionFailedResult result = ModuleActionResult.Failure(error: error);
        string json = JsonSerializer.Serialize(value: result, options: Options);
        string direct = JsonSerializer.Serialize(value: error, inputType: error.GetType(), options: Options);
        await Assert.That(value: json).IsEqualTo(expected: "{\"error\":" + direct + "}");

        ModuleActionFailedResult? restored = JsonSerializer.Deserialize<ModuleActionFailedResult>(
            json: json, options: Options);
        await Assert.That(value: restored!.Error).IsEqualTo(expected: error);
        await Assert.That(value: restored.Message).IsEqualTo(expected: error.Message);
    }

    /// <summary>Без Shared код остаётся неизвестным для SDK, а идентификаторы отбрасываются.</summary>
    [Test]
    [MethodDataSource(methodNameProvidingDataSource: nameof(RoutingErrors))]
    public async Task SdkOnly_ShouldRetainOnlyCodeAndMessage(ModuleError error)
    {
        JsonSerializerOptions sdk = DockCoreJsonConfigurator.CreateOptions();
        string json = JsonSerializer.Serialize(value: error, options: Options);
        ModuleError? restored = JsonSerializer.Deserialize<ModuleError>(json: json, options: sdk);
        await Assert.That(value: restored).IsTypeOf<ModuleError>();
        await Assert.That(value: restored!.Code).IsEqualTo(expected: error.Code);
        await Assert.That(value: restored.Message).IsEqualTo(expected: error.Message);

        JsonElement output = JsonSerializer.SerializeToElement(value: error, options: sdk);
        await Assert.That(value: output.EnumerateObject().Select(selector: static field => field.Name))
            .IsEquivalentTo(expected: ["code", "message"]);
    }

    /// <summary>Известная ошибка требует корректные поля своего контракта.</summary>
    [Test]
    [Arguments(values: """{"type":"error","code":"node_mismatch","message":"missing","moduleId":"x"}""")]
    [Arguments(values: """{"type":"error","code":"node_mismatch","message":"missing","nodeId":null}""")]
    [Arguments(values: """{"type":"error","code":"module_not_found","message":"missing","nodeId":"x"}""")]
    [Arguments(values: """{"type":"error","code":"module_not_found","message":"missing","moduleId":null}""")]
    [Arguments(values: """{"type":"error","code":"module_unavailable","state":"faulted"}""")]
    [Arguments(values: """{"type":"error","code":"module_unavailable","moduleId":"x"}""")]
    [Arguments(values: """{"type":"error","code":"module_unavailable","moduleId":"x","state":2}""")]
    [Arguments(values: """{"type":"error","code":"module_unavailable","moduleId":"x","state":"bad"}""")]
    [Arguments(values: """{"type":"error","code":"module_unavailable","moduleId":"x","state":"running, stopped"}""")]
    [Arguments(values: """{"type":"error","code":"module_unavailable","moduleId":"x","state":"initializing, running"}""")]
    public void InvalidFields_ShouldRejectMalformedResponse(string json)
    {
        Assert.Throws<JsonException>(action: () => JsonSerializer.Deserialize<AgentResponse>(
            json: json, options: Options));
    }
}
