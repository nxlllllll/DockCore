using System.Text.Json;
using DockCore.Sdk.Errors;
using DockCore.Sdk.Modules.Errors;
using DockCore.Shared;
using DockCore.Shared.Errors;
using DockCore.Shared.Validation;
using DockCore.Tests.Fixtures.Common;

namespace DockCore.Tests.Shared.Errors;

/// <summary>Проверяет границы категорий ошибок и передачу нарушений правил валидации.</summary>
public sealed class OperationErrorContractTests
{
    private static readonly JsonSerializerOptions Options = new JsonSerializerOptions().AddDockCoreJsonContracts();

    /// <summary>Ошибки вызова агента сохраняют код, тип и адрес узла.</summary>
    [Test]
    [Arguments(values: [typeof(NodeNotFoundError), "node_not_found"])]
    [Arguments(values: [typeof(NodeOfflineError), "node_offline"])]
    [Arguments(values: [typeof(AgentTimeoutError), "agent_timeout"])]
    [Arguments(values: [typeof(AgentConnectionLostError), "agent_connection_lost"])]
    [Arguments(values: [typeof(AgentInvocationFailedError), "agent_invocation_failed"])]
    public async Task AgentFailure_ShouldRoundTripNodeId(Type type, string code)
    {
        string json = $$"""{"code":"{{code}}","nodeId":"{{TestNode.Id}}"}""";
        OperationError? error = JsonSerializer.Deserialize<OperationError>(json: json, options: Options);
        await Assert.That(value: error!.GetType()).IsEqualTo(expected: type);
        await Assert.That(value: error.Code).IsEqualTo(expected: code);
        string output = JsonSerializer.Serialize(value: error, options: Options);
        using JsonDocument document = JsonDocument.Parse(json: output);
        await Assert.That(value: document.RootElement.GetProperty(propertyName: "nodeId").GetString())
            .IsEqualTo(expected: TestNode.Id);
        await Assert.That(value: JsonSerializer.Deserialize<OperationError>(json: output, options: Options))
            .IsEqualTo(expected: error);
    }

    /// <summary>Сообщение известной ошибки формирует модель, порядок нарушений сохраняется.</summary>
    [Test]
    public async Task ValidationFailure_ShouldRoundTripAllViolations()
    {
        const string Input = """
            {
              "code":"VALIDATION_FAILED",
              "message":"ignored",
              "errors":[
                {"code":"invalid_platform","message":"Invalid platform.","propertyName":"node.platform"},
                {"code":"duplicate","message":"Duplicate ID."}
              ]
            }
            """;
        OperationError? error = JsonSerializer.Deserialize<OperationError>(json: Input, options: Options);
        await Assert.That(value: error).IsTypeOf<ValidationFailedError>();

        ValidationFailedError failure = (ValidationFailedError)error!;
        await Assert.That(value: failure.Code).IsEqualTo(expected: "validation_failed");
        await Assert.That(value: failure.Message).IsEqualTo(expected: "Request validation failed.");
        await Assert.That(value: failure.Errors.Length).IsEqualTo(expected: 2);
        await Assert.That(value: failure.Errors[0].PropertyName).IsEqualTo(expected: "node.platform");
        await Assert.That(value: failure.Errors[1].PropertyName).IsNull();

        string json = JsonSerializer.Serialize(value: error, options: Options);
        await Assert.That(value: json).IsEqualTo(expected:
            """{"code":"validation_failed","message":"Request validation failed.","errors":[""" +
            """{"code":"invalid_platform","message":"Invalid platform.","propertyName":"node.platform"},""" +
            """{"code":"duplicate","message":"Duplicate ID."}]}""");
        ValidationFailedError? restored = JsonSerializer.Deserialize<ValidationFailedError>(
            json: json, options: Options);
        await Assert.That(value: restored!.Errors.SequenceEqual(second: failure.Errors)).IsTrue();
    }

    /// <summary>Код из другой категории обрабатывается как неизвестный без утечки полей.</summary>
    [Test]
    [Arguments(values: "execution_failed")]
    [Arguments(values: "node_mismatch")]
    [Arguments(values: "future_error")]
    public async Task UnknownOperationError_ShouldKeepOnlyPublicFields(string code)
    {
        string json = $$"""
            {"code":"{{code}}","message":"","local":"private"}
            """;
        OperationError? error = JsonSerializer.Deserialize<OperationError>(json: json, options: Options);
        await Assert.That(value: error).IsTypeOf<OperationError>();
        Error common = error!;
        await Assert.That(value: common.Code).IsEqualTo(expected: code);
        await Assert.That(value: common.Message).IsEqualTo(expected: String.Empty);
        await Assert.That(value: JsonSerializer.Serialize(value: error, options: Options))
            .IsEqualTo(expected: $$"""{"code":"{{code}}","message":""}""");
    }

    /// <summary>Расширения транспортных ошибок не регистрируют ошибки операций как ошибки модулей.</summary>
    [Test]
    public async Task ModuleError_ShouldNotResolveOperationCode()
    {
        const string Json = """{"code":"validation_failed","message":"Rejected.","errors":[]}""";
        ModuleError? error = JsonSerializer.Deserialize<ModuleError>(json: Json, options: Options);
        await Assert.That(value: error).IsTypeOf<ModuleError>();
        await Assert.That(value: JsonSerializer.Serialize(value: error, options: Options))
            .IsEqualTo(expected: """{"code":"validation_failed","message":"Rejected."}""");
    }

    /// <summary>При создании ошибки обязателен непустой список без пустых ссылок.</summary>
    [Test]
    public void ValidationFailure_ShouldRejectMissingViolations()
    {
        Assert.Throws<ArgumentException>(action: () => _ = new ValidationFailedError(errors: default));
        Assert.Throws<ArgumentException>(action: () => _ = new ValidationFailedError(errors: []));
        Assert.Throws<ArgumentNullException>(action: () => _ = new ValidationFailedError(errors: [null!]));
    }

    /// <summary>Десериализация не обходит проверки конструктора.</summary>
    [Test]
    public void ValidationFailure_ShouldRejectEmptyCollection()
    {
        Assert.Throws<ArgumentException>(action: () => JsonSerializer.Deserialize<OperationError>(
            json: """{"code":"validation_failed","errors":[]}""", options: Options));
    }

    /// <summary>Разбор отклоняет неполную ошибку или нарушение без обязательных полей.</summary>
    [Test]
    [Arguments(values: """{"code":"unknown"}""")]
    [Arguments(values: """{"message":"Rejected."}""")]
    [Arguments(values: """{"code":"validation_failed"}""")]
    [Arguments(values: """{"code":"validation_failed","errors":null}""")]
    [Arguments(values: """{"code":"validation_failed","errors":[null]}""")]
    [Arguments(values: """{"code":"validation_failed","errors":[{"message":"Invalid."}]}""")]
    [Arguments(values: """{"code":"validation_failed","errors":[{"code":"invalid"}]}""")]
    public void OperationError_ShouldRejectMalformedJson(string json)
    {
        Assert.Throws<JsonException>(action: () =>
            JsonSerializer.Deserialize<OperationError>(json: json, options: Options));
    }
}
