using System.Runtime.InteropServices;
using System.Text.Json;
using DockCore.Sdk;
using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Modules;
using DockCore.Sdk.Modules.Enums;
using DockCore.Sdk.Modules.Errors;
using DockCore.Sdk.Modules.Models;
using DockCore.Sdk.Modules.Results;
using DockCore.Sdk.Modules.Routing;
using DockCore.Sdk.Sdui.Models;
using DockCore.Sdk.Sdui.Nodes;
using DockCore.Sdk.Serialization;
using DockCore.Tests.Fixtures.Common;
using DockCore.Tests.Fixtures.Modules;

namespace DockCore.Tests.Sdk.Modules;

/// <summary>
/// Проверяет контракт плагина <see cref="IDockModule"/>, маршрутизацию
/// <see cref="ModuleRoute"/> и результаты <see cref="ModuleActionResult"/>.
/// </summary>
public sealed class DockModuleContractTests
{
    private static readonly JsonSerializerOptions SerializerOptions = DockCoreJsonConfigurator.CreateOptions();

    /// <summary>Версия контракта SDUI берётся из метаданных сборки и сериализуется в четырёхчастную строку.</summary>
    [Test]
    public async Task SduiContract_ShouldDeriveFourPartVersionFromAssemblyMetadata()
    {
        Version? assemblyVersion = typeof(SduiContract).Assembly.GetName().Version;
        await Assert.That(value: assemblyVersion).IsNotNull();
        await Assert.That(value: SduiContract.Version).IsEqualTo(expected: assemblyVersion);
        await Assert.That(value: SduiContract.Version).IsEqualTo(
            expected: new Version(major: 1, minor: 0, build: 0, revision: 0)
        );

        string json = JsonSerializer.Serialize(value: SduiContract.Version, options: SerializerOptions);
        await Assert.That(value: json).IsEqualTo(expected: "\"1.0.0.0\"");
    }

    /// <summary>Запрос команды отклоняет пустые идентификаторы до вызова модуля.</summary>
    [Test]
    [Arguments(values: """{"nodeId":"","moduleId":"logs","command":"start"}""")]
    [Arguments(values: $$"""{"nodeId":"{{TestNode.Id}}","moduleId":"  ","command":"start"}""")]
    public void ActionRequest_ShouldRejectBlankIdentifiers(string json)
    {
        Assert.Throws<JsonException>(action: () =>
            JsonSerializer.Deserialize<SduiActionRequest>(json: json, options: SerializerOptions));
    }

    /// <summary>Конверты SDUI получают четырёхчастную версию по умолчанию и отклоняют невалидные версии в JSON.</summary>
    [Test]
    public async Task SduiEnvelopes_ShouldDefaultToFourPartVersion_AndRejectInvalidVersions()
    {
        SduiScreen screen = new SduiScreen
        {
            ScreenId = "test.screen",
            Title = "Test",
            Root = new DividerNode(),
        };
        SduiActionRequest request = new SduiActionRequest
        {
            NodeId = TestNode.Home,
            ModuleId = new ModuleId(Value: "docker.compose"),
            Command = "stack.stop",
        };

        await Assert.That(value: screen.ContractVersion).IsEqualTo(expected: SduiContract.Version);
        await Assert.That(value: request.ContractVersion).IsEqualTo(expected: SduiContract.Version);

        string screenJson = JsonSerializer.Serialize(value: screen, options: SerializerOptions);
        string requestJson = JsonSerializer.Serialize(value: request, options: SerializerOptions);
        await Assert.That(value: screenJson).Contains(expected: "\"contractVersion\":\"1.0.0.0\"");
        await Assert.That(value: requestJson).Contains(expected: "\"contractVersion\":\"1.0.0.0\"");

        string[] invalidVersionLiterals = ["null", "1", "\"1.0\"", "\"1.0.0\"", "\"not-a-version\""];
        foreach (string literal in invalidVersionLiterals)
        {
            string invalidScreenJson =
                $"{{\"contractVersion\":{literal},\"screenId\":\"s\"," +
                "\"title\":\"T\",\"root\":{\"type\":\"divider\"}}";
            Assert.Throws<JsonException>(action: () =>
                _ = JsonSerializer.Deserialize<SduiScreen>(json: invalidScreenJson, options: SerializerOptions)
            );

            string invalidRequestJson = $$"""
                {"contractVersion":{{literal}},"nodeId":"{{TestNode.Id}}","moduleId":"m","command":"c"}
                """;
            Assert.Throws<JsonException>(action: () =>
                _ = JsonSerializer.Deserialize<SduiActionRequest>(json: invalidRequestJson, options: SerializerOptions)
            );
        }

        Assert.Throws<JsonException>(action: () =>
            _ = JsonSerializer.Serialize(value: new Version(major: 1, minor: 0), options: SerializerOptions)
        );
        Version? nullableVersion = JsonSerializer.Deserialize<Version?>(json: "null", options: SerializerOptions);
        await Assert.That(value: nullableVersion).IsNull();
        string nullJson = JsonSerializer.Serialize<Version?>(value: null, options: SerializerOptions);
        await Assert.That(value: nullJson).IsEqualTo(expected: "null");
    }

    /// <summary>Пустой подпуть без query возвращает синглтон ModuleRoute.Main.</summary>
    [Test]
    [Arguments(values: null)]
    [Arguments(values: "")]
    [Arguments(values: "   ")]
    [Arguments(values: "/")]
    [Arguments(values: "///")]
    public async Task ModuleRouteParse_ShouldReturnMainSingleton_WhenSubPathAndQueryEmpty(string? subPath)
    {
        ModuleRoute route = ModuleRoute.Parse(subPath: subPath);

        await Assert.That(value: ReferenceEquals(objA: route, objB: ModuleRoute.Main)).IsTrue();
        await Assert.That(value: route.Query).IsEmpty();
    }

    /// <summary>Пустой подпуть с параметрами query возвращает изолированный MainModuleRoute.</summary>
    [Test]
    public async Task ModuleRouteParse_ShouldReturnMainRouteWithQuery_WhenSubPathEmptyAndQueryProvided()
    {
        Dictionary<string, string> query = new Dictionary<string, string>(comparer: StringComparer.Ordinal)
        {
            ["window"] = "1h",
        };

        ModuleRoute route = ModuleRoute.Parse(subPath: null, query: query);
        query["window"] = "24h";
        query["extra"] = "mutated";

        await Assert.That(value: route).IsTypeOf<MainModuleRoute>();
        await Assert.That(value: route.Query["window"]).IsEqualTo(expected: "1h");
        await Assert.That(value: route.Query.ContainsKey(key: "extra")).IsFalse();
    }

    /// <summary>Параметр с null отклоняется до вычисления хеш-кода маршрута.</summary>
    [Test]
    [Arguments(values: null)]
    [Arguments(values: "logs/service")]
    public async Task ModuleRouteParse_ShouldRejectNullQueryValue(string? subPath)
    {
        Dictionary<string, string> query = new Dictionary<string, string>(comparer: StringComparer.Ordinal)
        {
            ["tail"] = null!,
        };

        ArgumentException exception = Assert.Throws<ArgumentException>(
            action: () => _ = ModuleRoute.Parse(subPath: subPath, query: query)
        );
        await Assert.That(value: exception.ParamName).IsEqualTo(expected: nameof(query));
    }

    /// <summary>Подмаршрут разбивается на нормализованные сегменты с сохранением query.</summary>
    [Test]
    public async Task ModuleRouteParse_ShouldSplitSubRouteSegments_AndPreserveQuery()
    {
        Dictionary<string, string> query = new Dictionary<string, string>(comparer: StringComparer.Ordinal)
        {
            ["tail"] = "200",
        };

        ModuleRoute route = ModuleRoute.Parse(subPath: " /logs//worker-jobs/ ", query: query);

        await Assert.That(value: route).IsTypeOf<SubModuleRoute>();
        SubModuleRoute subRoute = (SubModuleRoute)route;
        await Assert.That(value: subRoute.Segments).IsEquivalentTo(expected: ["logs", "worker-jobs"]);
        await Assert.That(value: subRoute.SubPath).IsEqualTo(expected: "logs/worker-jobs");
        await Assert.That(value: subRoute.Query["tail"]).IsEqualTo(expected: "200");

        SubModuleRoute dottedFile = (SubModuleRoute)ModuleRoute.Parse(subPath: "configs/nginx.conf");
        await Assert.That(value: dottedFile.Segments).IsEquivalentTo(expected: ["configs", "nginx.conf"]);
    }

    /// <summary>Попытки path traversal и запрещённые символы в подпути отклоняются с ArgumentException.</summary>
    [Test]
    [Arguments(values: "logs/../../etc/passwd")]
    [Arguments(values: "logs/./worker")]
    [Arguments(values: "logs\\..\\secret")]
    [Arguments(values: "logs\0secret")]
    [Arguments(values: "logs/worker\njobs")]
    [Arguments(values: "\r\n")]
    [Arguments(values: " \t ")]
    public void ModuleRouteParse_ShouldRejectTraversalAndForbiddenCharacters(string invalidSubPath)
        => Assert.Throws<ArgumentException>(action: () => _ = ModuleRoute.Parse(subPath: invalidSubPath));

    /// <summary>ModuleRoute поддерживает структурное равенство и использование в качестве ключа словаря.</summary>
    [Test]
    public async Task ModuleRoute_ShouldSupportStructuralEqualityAndDictionaryLookup()
    {
        Dictionary<string, string> queryA = new Dictionary<string, string>(comparer: StringComparer.Ordinal)
        {
            ["tail"] = "200",
            ["follow"] = "true",
        };
        Dictionary<string, string> queryB = new Dictionary<string, string>(comparer: StringComparer.Ordinal)
        {
            ["follow"] = "true",
            ["tail"] = "200",
        };

        ModuleRoute subA = ModuleRoute.Parse(subPath: "logs/worker-jobs", query: queryA);
        ModuleRoute subB = ModuleRoute.Parse(subPath: "/logs/worker-jobs/", query: queryB);
        ModuleRoute subReordered = ModuleRoute.Parse(subPath: "worker-jobs/logs", query: queryA);
        ModuleRoute mainA = ModuleRoute.Parse(subPath: null, query: queryA);
        ModuleRoute mainB = ModuleRoute.Parse(subPath: "/", query: queryB);

        await Assert.That(value: subA).IsEqualTo(expected: subB);
        await Assert.That(value: subA.GetHashCode()).IsEqualTo(expected: subB.GetHashCode());
        await Assert.That(value: subA.Equals(other: subReordered)).IsFalse();
        await Assert.That(value: mainA).IsEqualTo(expected: mainB);
        await Assert.That(value: mainA.GetHashCode()).IsEqualTo(expected: mainB.GetHashCode());
        await Assert.That(value: mainA.Equals(other: subA)).IsFalse();

        Dictionary<ModuleRoute, string> cache = new Dictionary<ModuleRoute, string>
        {
            [subA] = "sub-screen",
            [mainA] = "main-screen",
        };
        await Assert.That(value: cache[subB]).IsEqualTo(expected: "sub-screen");
        await Assert.That(value: cache[mainB]).IsEqualTo(expected: "main-screen");
        await Assert.That(value: cache.ContainsKey(key: subReordered)).IsFalse();
    }

    /// <summary>Манифест модуля подставляет значения по умолчанию и проверяет битовые флаги платформ.</summary>
    [Test]
    public async Task ModuleManifest_ShouldApplyExpectedDefaults_AndCheckPlatformFlags()
    {
        ModuleManifest crossPlatform = new ModuleManifest
        {
            Id = new ModuleId(Value: "core.diagnostics"),
            DisplayName = "CoreDiagnostics",
            Version = new Version(major: 1, minor: 0, build: 0, revision: 0),
        };

        await Assert.That(value: crossPlatform.MinSdkVersion).IsEqualTo(expected: SduiContract.Version);
        await Assert.That(value: crossPlatform.SupportedPlatforms).IsEqualTo(expected: ModulePlatforms.All);
        await Assert.That(value: crossPlatform.SupportsPlatform(platform: ModulePlatforms.Windows)).IsTrue();
        await Assert.That(value: crossPlatform.SupportsPlatform(platform: ModulePlatforms.Linux)).IsTrue();
        await Assert.That(value: crossPlatform.SupportsPlatform(platform: ModulePlatforms.MacOs)).IsTrue();
        await Assert.That(value: crossPlatform.SupportsPlatform(platform: ModulePlatforms.None)).IsFalse();

        ModuleManifest unixOnly = crossPlatform with
        {
            SupportedPlatforms = ModulePlatforms.Linux | ModulePlatforms.MacOs,
        };
        await Assert.That(value: unixOnly.SupportsPlatform(platform: ModulePlatforms.Windows)).IsFalse();
        await Assert.That(value: unixOnly.SupportsPlatform(platform: ModulePlatforms.Linux)).IsTrue();
        await Assert.That(value: unixOnly.SupportsPlatform(platform: ModulePlatforms.MacOs)).IsTrue();
    }

    /// <summary>Контексты рендера и действия заполняют ожидаемые значения по умолчанию.</summary>
    [Test]
    public async Task ModuleContexts_ShouldApplyExpectedDefaults()
    {
        ModuleRenderContext renderContext = new ModuleRenderContext
        {
            NodeId = TestNode.Home,
        };
        await Assert.That(value: ReferenceEquals(objA: renderContext.Route, objB: ModuleRoute.Main)).IsTrue();

        ModuleActionContext actionContext = new ModuleActionContext
        {
            NodeId = TestNode.Home,
            Command = "stack.stop",
        };
        await Assert.That(value: actionContext.Payload).IsNull();
        await Assert.That(value: actionContext.ConfirmedInput).IsNull();
    }

    /// <summary>Код каждой ошибки определяется её типом и попадает в JSON один раз.</summary>
    [Test]
    public async Task ModuleErrors_ShouldSerializeOneStableCodePerType()
    {
        Dictionary<string, ModuleError> errors = new Dictionary<string, ModuleError>(comparer: StringComparer.Ordinal)
        {
            ["unknown_command"] = new UnknownCommandError { Command = "restart" },
            ["invalid_payload"] = new InvalidPayloadError { Reason = "missing name" },
            ["confirmation_required"] = new ConfirmationRequiredError { RequiredInput = "confirm" },
            ["execution_failed"] = new ExecutionFailedError { Operation = "restart", Reason = "offline" },
        };

        foreach (KeyValuePair<string, ModuleError> entry in errors)
        {
            ModuleError error = entry.Value;
            await Assert.That(value: error.Code).IsEqualTo(expected: entry.Key);
            JsonElement json = JsonSerializer.SerializeToElement(value: error, options: SerializerOptions);
            JsonProperty code = json.EnumerateObject().Single(predicate: property => property.NameEquals(text: "code"));
            await Assert.That(value: code.Value.GetString()).IsEqualTo(expected: error.Code);
            await Assert.That(value: json.GetProperty(propertyName: "message").GetString())
                .IsEqualTo(expected: error.Message);
            ModuleError? restored = json.Deserialize<ModuleError>(options: SerializerOptions);
            await Assert.That(value: restored).IsEqualTo(expected: error);
        }
    }

    /// <summary>Наследник стандартной ошибки сохраняет код и поля родителя.</summary>
    [Test]
    public async Task ModuleError_ShouldInheritCodeFromBaseType()
    {
        ModuleError error = new DerivedExecutionFailedError
        {
            Operation = "start",
            Reason = "offline",
            LocalDetails = "private-details",
        };
        await Assert.That(value: error.Code).IsEqualTo(expected: "execution_failed");
        JsonElement json = JsonSerializer.SerializeToElement(value: error, options: SerializerOptions);
        await Assert.That(value: json.EnumerateObject().Select(selector: property => property.Name))
            .IsEquivalentTo(expected: ["code", "message", "operation", "reason"]);
        await Assert.That(value: json.GetRawText()).DoesNotContain(expected: "private-details");
        await Assert.That(value: json.Deserialize<ModuleError>(options: SerializerOptions)).IsEqualTo(
            expected: new ExecutionFailedError { Operation = "start", Reason = "offline" }
        );
    }

    /// <summary>Регистр входного кода не влияет на тип и канонический код ошибки.</summary>
    [Test]
    public async Task ModuleError_ShouldResolveUppercaseCode()
    {
        const string Json = """{"code":"EXECUTION_FAILED","operation":"start","reason":"offline"}""";
        ModuleError? restored = JsonSerializer.Deserialize<ModuleError>(json: Json, options: SerializerOptions);
        await Assert.That(value: restored).IsTypeOf<ExecutionFailedError>();
        await Assert.That(value: restored!.Code).IsEqualTo(expected: "execution_failed");
    }

    /// <summary>Стандартные настройки .NET не дублируют сообщение ошибки.</summary>
    [Test]
    public async Task ModuleError_ShouldWriteMessageOnceWithDefaultOptions()
    {
        ModuleError error = new InvalidPayloadError { Reason = "missing name" };
        JsonElement json = JsonSerializer.SerializeToElement(value: error);
        int messages = json.EnumerateObject().Count(predicate: property =>
            String.Equals(a: property.Name, b: "message", comparisonType: StringComparison.OrdinalIgnoreCase)
        );
        await Assert.That(value: messages).IsEqualTo(expected: 1);
    }

    /// <summary>SDK передаёт только код и публичное сообщение ошибки стороннего модуля.</summary>
    [Test]
    public async Task ModuleError_ShouldKeepPluginDetailsLocal()
    {
        ContainerNotFoundError error = new ContainerNotFoundError { ContainerId = "private-id" };
        ModuleActionFailedResult failed = ModuleActionResult.Failure(error: error);
        await Assert.That(value: failed.Error).IsEqualTo(expected: error);
        await Assert.That(value: failed.Message).IsEqualTo(expected: "Container not found.");
        string json = JsonSerializer.Serialize(value: failed, options: SerializerOptions);
        await Assert.That(value: json).DoesNotContain(expected: "private-id");
        await Assert.That(value: json).Contains(expected: "docker.container_not_found");
        await Assert.That(value: json).Contains(expected: "Container not found.");

        JsonElement direct = JsonSerializer.SerializeToElement<ModuleError>(value: error, options: SerializerOptions);
        await Assert.That(value: direct.EnumerateObject().Select(selector: property => property.Name))
            .IsEquivalentTo(expected: ["code", "message"]);
        await Assert.That(value: direct.GetProperty(propertyName: "code").GetString()).IsEqualTo(expected: error.Code);
        await Assert.That(value: direct.GetProperty(propertyName: "message").GetString())
            .IsEqualTo(expected: error.Message);
    }

    /// <summary>Пустое сообщение плагина сохраняется без подстановок.</summary>
    [Test]
    [Arguments(values: "")]
    [Arguments(values: "   ")]
    public async Task ModuleError_ShouldPreserveBlankPluginMessage(string message)
    {
        ModuleError error = new BlankMessageError(message: message);
        string json = JsonSerializer.Serialize(value: error, options: SerializerOptions);
        ModuleError? restored = JsonSerializer.Deserialize<ModuleError>(json: json, options: SerializerOptions);
        await Assert.That(value: restored!.Message).IsEqualTo(expected: message);
    }

    /// <summary>При неизвестном коде дополнительные поля не сохраняются.</summary>
    [Test]
    public async Task ModuleError_ShouldDiscardUnrecognizedFields()
    {
        const string Json = """{"details":{"id":42},"message":"Try again.","code":"future.retry"}""";
        ModuleError? error = JsonSerializer.Deserialize<ModuleError>(json: Json, options: SerializerOptions);
        await Assert.That(value: error).IsTypeOf<ModuleError>();
        await Assert.That(value: error!.Code).IsEqualTo(expected: "future.retry");
        await Assert.That(value: error.Message).IsEqualTo(expected: "Try again.");
        string serialized = JsonSerializer.Serialize(value: error, options: SerializerOptions);
        await Assert.That(value: serialized).DoesNotContain(expected: "details");
    }

    /// <summary>Некорректный JSON не принимается за ошибку с неизвестным кодом.</summary>
    [Test]
    [Arguments(values: "[]")]
    [Arguments(values: """{"message":"Try again."}""")]
    [Arguments(values: """{"Code":"future.retry","message":"Try again."}""")]
    [Arguments(values: """{"code":42,"message":"Try again."}""")]
    [Arguments(values: """{"code":"","message":"Try again."}""")]
    [Arguments(values: """{"code":"   ","message":"Try again."}""")]
    [Arguments(values: """{"code":"future.retry"}""")]
    [Arguments(values: """{"code":"future.retry","message":null}""")]
    [Arguments(values: """{"code":"future.retry","message":42}""")]
    [Arguments(values: """{"code":"confirmation_required","requiredInput":null}""")]
    [Arguments(values: """{"code":"invalid_payload","reason":null}""")]
    [Arguments(values: """{"code":"execution_failed","message":"Missing fields."}""")]
    public void ModuleError_ShouldRejectMalformedError(string json)
    {
        Assert.Throws<JsonException>(action: () =>
            _ = JsonSerializer.Deserialize<ModuleError>(json: json, options: SerializerOptions)
        );
    }

    /// <summary>При чтении JSON сохраняется исключение из свойства RequiredInput.</summary>
    [Test]
    [Arguments(values: """{"code":"confirmation_required","requiredInput":""}""")]
    [Arguments(values: """{"code":"confirmation_required","requiredInput":"   "}""")]
    public void ModuleError_ShouldRejectBlankConfirmationInput(string json)
    {
        Assert.Throws<ArgumentException>(action: () =>
            _ = JsonSerializer.Deserialize<ModuleError>(json: json, options: SerializerOptions)
        );
    }

    /// <summary>Успех сохраняет исходный экран и сообщение.</summary>
    [Test]
    public async Task ModuleActionResult_Success_ShouldReturnScreenAndMessage()
    {
        SduiScreen screen = new SduiScreen
        {
            ScreenId = "test",
            Title = "Test",
            Root = new DividerNode(),
        };

        ModuleActionSuccessResult success = ModuleActionResult.Success(screen: screen, message: "Done");
        await Assert.That(value: ReferenceEquals(objA: success.Screen, objB: screen)).IsTrue();
        await Assert.That(value: success.Message).IsEqualTo(expected: "Done");
    }

    /// <summary>Ошибка сохраняет команду и идентификатор модуля, если он задан.</summary>
    [Test]
    public async Task UnknownCommand_ShouldPreserveCommandAndOptionalModule()
    {
        ModuleActionFailedResult unknownNoModule = ModuleActionResult.UnknownCommand(command: "foo.bar");
        await Assert.That(value: unknownNoModule.Error).IsEqualTo(
            expected: new UnknownCommandError { Command = "foo.bar" }
        );
        await Assert.That(value: unknownNoModule.Message)
            .IsEqualTo(expected: "Command 'foo.bar' is not supported by this module.");

        ModuleId moduleId = new ModuleId(Value: "docker.compose");
        ModuleActionFailedResult unknownWithModule = ModuleActionResult.UnknownCommand(
            command: "foo.bar",
            moduleId: moduleId
        );
        await Assert.That(value: unknownWithModule.Error).IsEqualTo(
            expected: new UnknownCommandError { Command = "foo.bar", ModuleId = moduleId }
        );
        await Assert.That(value: unknownWithModule.Message)
            .IsEqualTo(expected: "Command 'foo.bar' is not supported by module 'docker.compose'.");
    }

    /// <summary>Ошибка сохраняет причину отклонения и имя поля.</summary>
    [Test]
    public async Task InvalidPayload_ShouldPreserveReasonAndOptionalField()
    {
        ModuleActionFailedResult invalidNoField = ModuleActionResult.InvalidPayload(reason: "body is required");
        await Assert.That(value: invalidNoField.Error).IsEqualTo(
            expected: new InvalidPayloadError { Reason = "body is required" }
        );
        await Assert.That(value: invalidNoField.Message).IsEqualTo(expected: "Invalid payload: body is required");

        ModuleActionFailedResult invalidField = ModuleActionResult.InvalidPayload(
            reason: "must be positive",
            fieldName: "timeoutSeconds"
        );
        await Assert.That(value: invalidField.Error).IsEqualTo(
            expected: new InvalidPayloadError { FieldName = "timeoutSeconds", Reason = "must be positive" }
        );
        await Assert.That(value: invalidField.Message)
            .IsEqualTo(expected: "Invalid payload field 'timeoutSeconds': must be positive");
    }

    /// <summary>В JSON попадает только ожидаемое подтверждение.</summary>
    [Test]
    public async Task ConfirmationRequired_ShouldKeepProvidedInputLocal()
    {
        ModuleActionFailedResult confirmMissing = ModuleActionResult.ConfirmationRequired(requiredInput: "prod");
        await Assert.That(value: confirmMissing.Error).IsEqualTo(
            expected: new ConfirmationRequiredError { RequiredInput = "prod" }
        );
        await Assert.That(value: confirmMissing.Message)
            .IsEqualTo(expected: "Confirmation is required: enter 'prod'.");

        ModuleActionFailedResult confirmMismatch = ModuleActionResult.ConfirmationRequired(
            requiredInput: "prod",
            providedInput: "dev"
        );
        await Assert.That(value: confirmMismatch.Error).IsEqualTo(expected: confirmMissing.Error);
        await Assert.That(value: confirmMismatch.Message)
            .IsEqualTo(expected: "Confirmation mismatch: expected 'prod', got 'dev'.");

        string json = JsonSerializer.Serialize(value: confirmMismatch, options: SerializerOptions);
        await Assert.That(value: json).Contains(expected: "\"requiredInput\":\"prod\"");
        await Assert.That(value: json).DoesNotContain(expected: "dev");
        await Assert.That(value: json).DoesNotContain(expected: "providedInput");
    }

    /// <summary>Сведения об операции сериализуются без исходного исключения.</summary>
    [Test]
    public async Task ExecutionFailed_ShouldKeepExceptionLocal()
    {
        Exception caughtCause;
        try
        {
            throw new InvalidOperationException(message: "Internal socket secret path");
        }
        catch (InvalidOperationException ex)
        {
            caughtCause = ex;
        }

        ModuleActionFailedResult failed = ModuleActionResult.ExecutionFailed(
            operation: "docker.restart",
            reason: "daemon unreachable",
            exception: caughtCause
        );
        await Assert.That(value: failed.Error).IsEqualTo(
            expected: new ExecutionFailedError { Operation = "docker.restart", Reason = "daemon unreachable" }
        );
        await Assert.That(value: ReferenceEquals(objA: failed.Exception, objB: caughtCause)).IsTrue();
        await Assert.That(value: failed.Message)
            .IsEqualTo(expected: "Operation 'docker.restart' failed: daemon unreachable");

        string failedJson = JsonSerializer.Serialize(value: failed, options: SerializerOptions);
        await Assert.That(value: failedJson).Contains(expected: "\"operation\":\"docker.restart\"");
        await Assert.That(value: failedJson).Contains(expected: "\"reason\":\"daemon unreachable\"");
        await Assert.That(value: failedJson).DoesNotContain(expected: "exception");
        await Assert.That(value: failedJson).DoesNotContain(expected: "Internal socket secret path");
    }

    /// <summary>Пустой текст нельзя использовать для подтверждения команды.</summary>
    [Test]
    [Arguments(values: "")]
    [Arguments(values: "   ")]
    public void ConfirmationRequired_ShouldRejectBlankInput(string input)
    {
        Assert.Throws<ArgumentException>(action: () => _ = new ConfirmationRequiredError { RequiredInput = input });
        Assert.Throws<ArgumentException>(action: () =>
            _ = ModuleActionResult.ConfirmationRequired(requiredInput: input)
        );
        Assert.Throws<ArgumentException>(action: () =>
            _ = ModuleActionResult.Failure(error: new ConfirmationRequiredError { RequiredInput = input })
        );
    }

    /// <summary>Фабрики сохраняют пустой текст команды, операции и причины.</summary>
    [Test]
    [Arguments(values: "")]
    [Arguments(values: "   ")]
    public async Task ModuleActionResult_ShouldPreserveBlankText(string text)
    {
        await Assert.That(value: ModuleActionResult.UnknownCommand(command: text).Error)
            .IsEqualTo(expected: new UnknownCommandError { Command = text });
        await Assert.That(value: ModuleActionResult.InvalidPayload(reason: text).Error)
            .IsEqualTo(expected: new InvalidPayloadError { Reason = text });
        await Assert.That(value: ModuleActionResult.ExecutionFailed(operation: text, reason: text).Error)
            .IsEqualTo(expected: new ExecutionFailedError { Operation = text, Reason = text });
    }

    /// <summary>Фабрики ModuleActionResult отклоняют null-аргументы с ArgumentNullException.</summary>
    [Test]
    public void ModuleActionResult_Factories_ShouldGuardAgainstInvalidArguments()
    {
        Assert.Throws<ArgumentNullException>(action: () => _ = ModuleActionResult.Failure(error: null!));
        Assert.Throws<ArgumentNullException>(action: () => _ = ModuleActionResult.Success(screen: null!));
        Assert.Throws<ArgumentNullException>(action: () => _ = ModuleActionResult.UnknownCommand(command: null!));
        Assert.Throws<ArgumentNullException>(action: () => _ = ModuleActionResult.InvalidPayload(reason: null!));
        Assert.Throws<ArgumentNullException>(action: () =>
            _ = ModuleActionResult.ConfirmationRequired(requiredInput: null!)
        );
        Assert.Throws<ArgumentNullException>(action: () =>
            _ = ModuleActionResult.ExecutionFailed(operation: null!, reason: "failed")
        );
        Assert.Throws<ArgumentNullException>(action: () =>
            _ = ModuleActionResult.ExecutionFailed(operation: "op", reason: null!)
        );
    }

    /// <summary>Полный жизненный цикл IDockModule выполняет инициализацию, рендер, команду и освобождение.</summary>
    [Test]
    public async Task DockModule_LifecycleMethods_ShouldInitializeRenderExecuteAndDispose()
    {
        MinimalTestModule concreteModule = new MinimalTestModule();
        IDockModule module = concreteModule;
        ModuleHostInfo host = new ModuleHostInfo
        {
            NodeId = TestNode.Home,
            HostName = "HOME-PC",
            OperatingSystem = new OperatingSystemInfo
            {
                Platform = ModulePlatforms.Windows,
                Name = "Windows 11 Pro",
                Version = new Version(major: 10, minor: 0, build: 26100, revision: 0),
                CpuArchitecture = Architecture.X64,
                IsElevated = true,
            },
            AgentVersion = new Version(major: 0, minor: 1, build: 0, revision: 0),
        };

        await module.InitializeAsync(host: host, cancellationToken: CancellationToken.None);
        await Assert.That(value: concreteModule.IsInitialized).IsTrue();

        SduiScreen screen = await module.RenderAsync(
            context: new ModuleRenderContext { NodeId = host.NodeId },
            cancellationToken: CancellationToken.None
        );
        await Assert.That(value: screen.ScreenId).IsEqualTo(expected: $"node.{TestNode.Id}.test.minimal");

        ModuleActionResult actionResult = await module.ExecuteAsync(
            context: new ModuleActionContext
            {
                NodeId = host.NodeId,
                Command = "unknown.op",
            },
            cancellationToken: CancellationToken.None
        );
        await Assert.That(value: actionResult is ModuleActionFailedResult { Error: UnknownCommandError }).IsTrue();

        await module.DisposeAsync();
        await Assert.That(value: concreteModule.IsDisposed).IsTrue();
    }
}
