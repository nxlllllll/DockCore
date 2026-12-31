using System.Text.Json;
using DockCore.Sdk.Results;
using DockCore.Shared;
using DockCore.Shared.Errors;
using DockCore.Shared.Results;
using DockCore.Shared.Validation;
using DockCore.Tests.Fixtures.Json;

namespace DockCore.Tests.Results;

/// <summary>Проверяет плоский JSON регистрации и проверку входящих ответов.</summary>
public sealed class RegisterNodeResultTests
{
    private static readonly JsonSerializerOptions Options = new JsonSerializerOptions().AddDockCoreJsonContracts();

    /// <summary>Реестр подключает один конвертер для однозначного результата.</summary>
    [Test]
    public async Task Registration_ShouldRequireOneSuccessAndOneFailure()
    {
        JsonSerializerOptions options = new JsonSerializerOptions();
        options.AddDockCoreJsonContracts().AddDockCoreJsonContracts();
        int count = options.Converters.Count(predicate: converter =>
            converter.CanConvert(typeToConvert: typeof(RegisterNodeResult)));
        await Assert.That(value: count).IsEqualTo(expected: 1);
        bool hasAgentConverter = options.Converters.Any(predicate: converter =>
            converter.CanConvert(typeToConvert: typeof(AgentCallResult)));
        await Assert.That(value: hasAgentConverter).IsFalse();
    }

    /// <summary>Подтверждение регистрации содержит только статус.</summary>
    [Test]
    public async Task Success_ShouldRoundTripJustStatus()
    {
        RegisterNodeResult result = new NodeRegistered();
        string json = JsonSerializer.Serialize(value: result, options: Options);
        await Assert.That(value: json).IsEqualTo(expected: """{"status":"success"}""");
        var restored = JsonSerializer.Deserialize<RegisterNodeResult>(json: json, options: Options);
        await Assert.That(value: restored.IsSuccess).IsTrue();
        await Assert.That(value: restored.Case).IsTypeOf<NodeRegistered>();
    }

    /// <summary>Результат сохраняет исходную ошибку, а JSON передаёт все нарушения по порядку.</summary>
    [Test]
    public async Task Validation_ShouldKeepTheEntireRejection()
    {
        ValidationFailedError failure = new ValidationFailedError(errors:
        [
            new ValidationError(Code: "invalid", Message: "Invalid.", PropertyName: "node.platform"),
            new ValidationError(Code: "duplicate", Message: "Duplicate."),
        ]);
        const string Json =
            """{"status":"error","code":"validation_failed","message":"Request validation failed.","errors":[""" +
            """{"code":"invalid","message":"Invalid.","propertyName":"node.platform"},""" +
            """{"code":"duplicate","message":"Duplicate."}]}""";

        RegisterNodeResult result = failure;
        await Assert.That(value: result.Case).IsSameReferenceAs(expected: failure);
        await Assert.That(value: JsonSerializer.Serialize(value: result, options: Options)).IsEqualTo(expected: Json);
        var restored = JsonSerializer.Deserialize<RegisterNodeResult>(json: Json, options: Options);
        await Assert.That(value: restored.TryGetError(error: out ValidationFailedError? validation)).IsTrue();
        await Assert.That(value: validation!.Errors.SequenceEqual(second: failure.Errors)).IsTrue();
    }

    /// <summary>Неизвестный отказ сохраняет публичную причину и отбрасывает посторонние данные.</summary>
    [Test]
    public async Task UnknownError_ShouldPreserveThePublicReason()
    {
        const string Json = """{"code":"future","secret":"private","message":"Unavailable","status":"error"}""";
        var result = JsonSerializer.Deserialize<RegisterNodeResult>(json: Json, options: Options);
        string reason = result.When.Match<string>()
            .Failure<OperationError>(handler: static error => error.Message)
            .Resolve();
        await Assert.That(value: reason).IsEqualTo(expected: "Unavailable");
        await Assert.That(value: JsonSerializer.Serialize(value: result, options: Options)).IsEqualTo(expected:
            """{"status":"error","code":"future","message":"Unavailable"}""");
    }

    /// <summary>Пустая структура не считается подтверждением регистрации.</summary>
    [Test]
    public void DefaultResult_ShouldNotSerializeAsSuccess()
        => Assert.Throws<InvalidOperationException>(action: static () =>
            JsonSerializer.Serialize(value: default(RegisterNodeResult), options: Options));

    /// <summary>Регистр имени статуса определяется настройками чтения.</summary>
    [Test]
    public async Task Status_ShouldRespectCaseInsensitiveNames()
    {
        JsonSerializerOptions options = new JsonSerializerOptions(options: Options)
        {
            PropertyNameCaseInsensitive = true,
        };
        const string Input = """{"STATUS":"success"}""";
        var result = JsonSerializer.Deserialize<RegisterNodeResult>(json: Input, options: options);
        await Assert.That(value: result.IsSuccess).IsTrue();
        Assert.Throws<JsonException>(action: () => JsonSerializer.Deserialize<RegisterNodeResult>(
            json: """{"status":"success","STATUS":"success"}""", options: options));
        Assert.Throws<JsonException>(action: () =>
            JsonSerializer.Deserialize<RegisterNodeResult>(json: Input, options: Options));
    }

    /// <summary>Имя дискриминатора нельзя занять полем отказа.</summary>
    [Test]
    public void Error_ShouldRejectStatusNameCollision()
    {
        JsonSerializerOptions options = new JsonSerializerOptions(options: Options)
        {
            PropertyNamingPolicy = new RecordingNamingPolicy(property: "Code", replacement: "status"),
        };
        RegisterNodeResult result = new AlreadyRegisteredError();
        Assert.Throws<InvalidOperationException>(action: () =>
            JsonSerializer.Serialize(value: result, options: options));
        Assert.Throws<InvalidOperationException>(action: () => JsonSerializer.Deserialize<RegisterNodeResult>(
            json: """{"status":"success"}""", options: options));
    }

    /// <summary>Отсутствующий, неизвестный или неоднозначный статус и неполный отказ недопустимы.</summary>
    [Test]
    [Arguments(values: "null")]
    [Arguments(values: "[]")]
    [Arguments(values: "{}")]
    [Arguments(values: """{"status":"failure"}""")]
    [Arguments(values: """{"status":null}""")]
    [Arguments(values: """{"status":1}""")]
    [Arguments(values: """{"status":"success","status":"error"}""")]
    [Arguments(values: """{"status":"success","code":"unexpected","message":"Rejected."}""")]
    [Arguments(values: """{"status":"error","code":"one","code":"two","message":"Rejected."}""")]
    [Arguments(values: """{"status":"error"}""")]
    [Arguments(values: """{"status":"error","code":"unknown"}""")]
    [Arguments(values: """{"status":"error","code":"validation_failed"}""")]
    public void Result_ShouldRejectMalformedReplies(string json)
        => Assert.Throws<JsonException>(action: () =>
            JsonSerializer.Deserialize<RegisterNodeResult>(json: json, options: Options));
}
