using System.Text.Json;
using System.Text.Json.Serialization;
using DockCore.Sdk.Modules.Errors;
using DockCore.Sdk.Modules.Results;
using DockCore.Sdk.Sdui.Models;
using DockCore.Sdk.Sdui.Nodes;
using DockCore.Sdk.Serialization;
using DockCore.Shared;
using DockCore.Shared.Transport;
using DockCore.Tests.Fixtures.Json;
using DockCore.Tests.Fixtures.Modules;

namespace DockCore.Tests.Generators;

/// <summary>Проверяет выполнение кода, сгенерированного в независимой сборке потребителя.</summary>
public sealed class JsonConverterGeneratorTests
{
    /// <summary>Условия пропуска действуют на необязательные поля и учитывают их тип.</summary>
    [Test]
    [Arguments(values: [JsonIgnoreCondition.Never, "Page", "{}", """{"count":0,"query":null}"""])]
    [Arguments(values: [JsonIgnoreCondition.WhenWritingNull, "Page", "{}", """{"count":0}"""])]
    [Arguments(values: [JsonIgnoreCondition.WhenWritingDefault, "Page", "{}", "{}"])]
    [Arguments(values: [JsonIgnoreCondition.WhenWritingDefault, "Page", """{"count":1}""", """{"count":1}"""])]
    [Arguments(values: [JsonIgnoreCondition.WhenWritingDefault, "Typed",
        """{"size":0,"label":"a"}""", """{"size":0,"label":"a"}"""])]
    [Arguments(values: [JsonIgnoreCondition.WhenWritingDefault, "Initialized",
        """{"number":0}""", """{"number":0,"total":1}"""])]
    [Arguments(values: [JsonIgnoreCondition.Never, "Nested",
        """{"main":{"label":"a"},"extra":null,"items":null}""",
        """{"main":{"size":null,"label":"a"},"extra":null,"items":null}"""])]
    [Arguments(values: [JsonIgnoreCondition.Never, "Nested",
        """{"main":{"label":"a"},"items":[]}""", """{"main":{"size":null,"label":"a"},"extra":null}"""])]
    [Arguments(values: [JsonIgnoreCondition.WhenWritingNull, "Nested",
        """{"main":{"label":"a"},"extra":null,"items":null}""", """{"main":{"label":"a"}}"""])]
    [Arguments(values: [JsonIgnoreCondition.WhenWritingDefault, "Nested",
        """{"main":{"label":"a"},"extra":{"label":"b"},"items":null}""",
        """{"main":{"label":"a"},"extra":{"label":"b"}}"""])]
    public async Task Optional_ShouldRespectDefaultIgnoreCondition(
        JsonIgnoreCondition condition,
        string type,
        string input,
        string expected)
    {
        JsonSerializerOptions options = JsonConverterFixture.Options();
        options.DefaultIgnoreCondition = condition;

        string json = JsonConverterFixture.RoundTrip(type: type, json: input, options: options);

        await Assert.That(value: json).IsEqualTo(expected: expected);
    }

    /// <summary>Обязательный объект и элементы необязательной коллекции не допускают null.</summary>
    [Test]
    [Arguments(values: """{"main":null}""")]
    [Arguments(values: """{"main":{"label":"a"},"items":[null]}""")]
    public void Nested_ShouldRejectNullContractValues(string json)
    {
        Assert.Throws<JsonException>(action: () => JsonConverterFixture.RoundTrip(type: "Nested", json: json));
    }

    /// <summary>Проверяет инициализатор, явную фабрику модели и именованное чтение с алиасом.</summary>
    [Test]
    [Arguments(values: ["Initialized", """{"number":4}""", """{"number":4,"total":5}"""])]
    [Arguments(values: ["Self", """{"value":7}""", """{"value":8}"""])]
    [Arguments(values: ["Named", """{"label":"a","size":3}""", """{"size":3,"label":"a"}"""])]
    [Arguments(values: ["Named", """{"label":"b"}""", """{"label":"b"}"""])]
    [Arguments(values: ["Typed", """{"label":"a","size":3}""", """{"size":3,"label":"a"}"""])]
    [Arguments(values: ["Typed", """{"label":"b"}""", """{"label":"b"}"""])]
    public async Task Create_ShouldRespectSelectedMode(string type, string input, string expected)
    {
        string json = JsonConverterFixture.RoundTrip(type: type, json: input);
        await Assert.That(value: json).IsEqualTo(expected: expected);
    }

    /// <summary>Проверяет порядок полей и независимость фабрик на трёх уровнях.</summary>
    [Test]
    [Arguments(values: ["Entry", """{"key":3}""", """{"key":3,"total":4}"""])]
    [Arguments(values: ["Extended", """{"value":6,"note":"x","key":2}""",
        """{"key":2,"total":3,"note":"x","value":6}"""])]
    public async Task Compose_ShouldUseOnlyTheFinalFactory(string type, string input, string expected)
    {
        string json = JsonConverterFixture.RoundTrip(type: type, json: input);
        await Assert.That(value: json).IsEqualTo(expected: expected);
    }

    /// <summary>Поддерживает явную реализацию свойств фрагмента.</summary>
    [Test]
    public async Task Include_ShouldReadExplicitInterfaceProperty()
    {
        const string Input = """{"note":"text"}""";
        string json = JsonConverterFixture.RoundTrip(type: "ExplicitStamp", json: Input);
        await Assert.That(value: json).IsEqualTo(expected: Input);
    }

    /// <summary>Обязательность поля сохраняется после наследования.</summary>
    [Test]
    public void Inherit_ShouldRequireBaseFields()
    {
        Assert.Throws<JsonException>(
            action: () => JsonConverterFixture.RoundTrip(type: "Extended", json: """{"value":8}"""));
    }

    /// <summary>Многоуровневый вариант включает поля каждого предка ровно один раз.</summary>
    [Test]
    [Arguments(values: "Root")]
    [Arguments(values: "Middle")]
    [Arguments(values: "Leaf")]
    [Arguments(values: "Container")]
    public async Task ExplicitVariant_ShouldIncludeEachAncestorOnce(string type)
    {
        const string Input = """{"number":7,"tag":"leaf","kind":"middle"}""";
        string json = JsonConverterFixture.RoundTrip(type: type, json: Input);
        await Assert.That(value: json).IsEqualTo(expected: """{"kind":"middle","tag":"leaf","number":7}""");
    }

    /// <summary>Незарегистрированный подкласс сохраняет только собственные поля без дискриминаторов предков.</summary>
    [Test]
    public async Task UnlistedSubclass_ShouldKeepItsOwnFieldsOnly()
    {
        const string Input = """{"number":7}""";
        string json = JsonConverterFixture.RoundTrip(type: "Unlisted", json: Input);
        await Assert.That(value: json).IsEqualTo(expected: Input);
    }

    /// <summary>Конкретный вариант наследует дискриминатор и write-only поля базового контракта.</summary>
    [Test]
    public async Task ConcreteVariant_ShouldInheritDiscriminatorAndWriteOnlyFields()
    {
        string json = JsonConverterFixture.RoundTrip(type: "Known", json: """{"number":7,"code":"KNOWN"}""");
        await Assert.That(value: json).IsEqualTo(expected: """{"code":"known","message":"computed","number":7}""");
    }

    /// <summary>Конкретный вариант отклоняет отсутствующий или чужой дискриминатор.</summary>
    [Test]
    [Arguments(values: """{"number":7,"code":"other"}""")]
    [Arguments(values: """{"number":7}""")]
    public void ConcreteVariant_ShouldRequireTheDeclaredDiscriminator(string json)
    {
        Assert.Throws<JsonException>(action: () => JsonConverterFixture.RoundTrip(type: "Known", json: json));
    }

    /// <summary>Известный вариант пересчитывает вычисляемое сообщение при десериализации.</summary>
    [Test]
    public async Task KnownVariant_ShouldComputeMessage()
    {
        string json = JsonConverterFixture.RoundTrip(type: "Issue", json: """{"number":7,"code":"KNOWN"}""");
        await Assert.That(value: json).IsEqualTo(expected: """{"code":"known","message":"computed","number":7}""");
    }

    /// <summary>Неизвестный вариант сохраняет исходный регистр кода и отбрасывает приватные поля.</summary>
    [Test]
    public async Task UnknownVariant_ShouldKeepOnlyPublicFieldsAndOriginalCase()
    {
        const string Input = """{"private":"secret","message":"next","code":"My.Plugin"}""";
        string json = JsonConverterFixture.RoundTrip(type: "Issue", json: Input);
        await Assert.That(value: json).IsEqualTo(expected: """{"code":"My.Plugin","message":"next"}""");
    }

    /// <summary>Некорректный JSON или отсутствующие обязательные поля варианта вызывают JsonException.</summary>
    [Test]
    [Arguments(values: "[]")]
    [Arguments(values: "{}")]
    [Arguments(values: """{"code":12,"message":"invalid"}""")]
    [Arguments(values: """{"code":" ","message":"invalid"}""")]
    [Arguments(values: """{"code":null,"message":"invalid"}""")]
    [Arguments(values: """{"code":"unknown"}""")]
    [Arguments(values: """{"code":"unknown","message":null}""")]
    [Arguments(values: """{"code":"known","message":"ignored"}""")]
    [Arguments(values: """{"code":"known","number":null}""")]
    public void InvalidInput_ShouldFailWithJsonException(string json)
    {
        Assert.Throws<JsonException>(action: () => JsonConverterFixture.RoundTrip(type: "Issue", json: json));
    }

    /// <summary>Успешный ответ потоково передаёт большой экран и пропускает отсутствующие опциональные поля.</summary>
    [Test]
    public async Task Success_ShouldStreamTheScreenAndSkipMissingOptionalFields()
    {
        JsonSerializerOptions options = JsonConverterFixture.Options();
        string text = new string(c: 'a', count: 100_000);
        SduiScreen screen = new SduiScreen
        {
            ScreenId = "sample",
            Title = "Sample",
            Root = new TextNode { Value = text },
        };
        JsonResponse reply = new JsonResponse(Result: ModuleActionResult.Success(screen: screen));
        string json = JsonSerializer.Serialize(value: reply, options: options);
        string payload = JsonSerializer.Serialize(value: screen, options: options);
        await Assert.That(value: json).IsEqualTo(expected: "{\"type\":\"success\",\"screen\":" + payload + "}");

        string reversed = "{\"unknown\":{\"type\":\"error\"},\"screen\":" + payload +
            ",\"message\":\"done\",\"type\":\"success\"}";
        JsonResponse? read = JsonSerializer.Deserialize<JsonResponse>(json: reversed, options: options);
        ModuleActionSuccessResult success = (ModuleActionSuccessResult)read!.Result;
        await Assert.That(value: success.Message).IsEqualTo(expected: "done");
        await Assert.That(value: ((TextNode)success.Screen.Root).Value).IsEqualTo(expected: text);
    }

    /// <summary>Ошибка расплющивается на два уровня и не раскрывает локальные детали плагина.</summary>
    [Test]
    public async Task Failure_ShouldFlattenTwoLevelsAndOmitPluginDetails()
    {
        JsonSerializerOptions options = JsonConverterFixture.Options();
        DerivedExecutionFailedError error = new DerivedExecutionFailedError
        {
            Operation = "sync",
            Reason = "offline",
            LocalDetails = "private",
        };
        JsonResponse reply = new JsonResponse(Result: ModuleActionResult.Failure(error: error));
        string json = JsonSerializer.Serialize(value: reply, options: options);
        using JsonDocument document = JsonDocument.Parse(json: json);
        JsonElement root = document.RootElement;
        string[] names = root.EnumerateObject().Select(selector: static property => property.Name).ToArray();
        await Assert.That(value: names).IsEquivalentTo(expected: ["type", "code", "message", "operation", "reason"]);
        await Assert.That(value: root.GetProperty(propertyName: "type").GetString()).IsEqualTo(expected: "error");
        await Assert.That(value: root.GetProperty(propertyName: "message").GetString())
            .IsEqualTo(expected: error.Message);
        await Assert.That(value: json).DoesNotContain(expected: "private");
        JsonResponse? read = JsonSerializer.Deserialize<JsonResponse>(json: json, options: options);
        ModuleActionFailedResult failure = (ModuleActionFailedResult)read!.Result;
        await Assert.That(value: failure.Error).IsEqualTo(
            expected: new ExecutionFailedError { Operation = error.Operation, Reason = error.Reason });
    }

    /// <summary>Порядок регистрации не меняет тип и поля записанного результата.</summary>
    [Test]
    [Arguments(values: "BasicFirst")]
    [Arguments(values: "DetailedFirst")]
    public async Task Flatten_ShouldPreserveDetailedResultRegardlessOfOrder(string type)
    {
        const string Input = """{"type":"detailed","message":"done","count":7}""";
        string json = JsonConverterFixture.RoundTrip(type: type, json: Input);
        await Assert.That(value: json).IsEqualTo(expected: Input);
    }

    /// <summary>Базовый результат сохраняет собственный дискриминатор.</summary>
    [Test]
    public async Task Flatten_ShouldPreserveBasicResult()
    {
        const string Input = """{"type":"basic","message":"done"}""";
        string json = JsonConverterFixture.RoundTrip(type: "DetailedFirst", json: Input);
        await Assert.That(value: json).IsEqualTo(expected: Input);
    }

    /// <summary>Локальный наследник сохраняет только поля ближайшего известного варианта.</summary>
    [Test]
    public async Task Flatten_ShouldWriteUnlistedSubtypeAsNearestRegisteredVariant()
    {
        string json = JsonConverterFixture.RoundTrip(type: "BasicFirst", json: """{"type":"local"}""");
        await Assert.That(value: json).IsEqualTo(expected: """{"type":"detailed","message":"local","count":3}""");
    }

    /// <summary>Обработчик неизвестного дискриминатора получает тип, имя свойства, значение и смещение в потоке.</summary>
    [Test]
    public async Task ExternalUnknown_ShouldReceiveTargetPropertyValueAndPosition()
    {
        const string Input = """{"type":"Future"}""";
        NotSupportedException exception = Assert.Throws<NotSupportedException>(action: () =>
            JsonSerializer.Deserialize<JsonResponse>(json: Input, options: JsonConverterFixture.Options()));
        await Assert.That(value: exception.Message).Contains(expected: "ModuleActionResult/type/Future/8");
    }

    /// <summary>Отсутствующий или невалидный дискриминатор не вызывает ветку OnUnknown.</summary>
    [Test]
    [Arguments(values: """{"type":null}""")]
    [Arguments(values: """{"type":"success","screen":null}""")]
    [Arguments(values: """{"type":"error","code":"other","message":"fails"}""")]
    [Arguments(values: """{"type":"error","code":"execution_failed","operation":"sync"}""")]
    public void MissingOrInvalidDiscriminator_ShouldNotSelectFallback(string json)
    {
        Assert.Throws<JsonException>(action: () =>
            JsonSerializer.Deserialize<JsonResponse>(json: json, options: JsonConverterFixture.Options()));
    }

    /// <summary>Optional учитывает политику именования JSON и сохраняет явно заданные имена полей.</summary>
    [Test]
    public async Task Optional_ShouldRespectPolicyAndPreserveExplicitNames()
    {
        JsonSerializerOptions options = JsonConverterFixture.Options();
        options.PropertyNamingPolicy = JsonNamingPolicy.PascalCase;
        options.PropertyNameCaseInsensitive = true;
        string json = JsonConverterFixture.RoundTrip(
            type: "Page", json: """{"count":5,"query":{},"subPath":"a"}""", options: options);
        await Assert.That(value: json).IsEqualTo(expected: """{"Count":5,"subPath":"a"}""");
    }

    /// <summary>Optional сохраняет непустые словари и корректно обрабатывает базовый тип без подполей.</summary>
    [Test]
    public async Task Optional_ShouldKeepNonEmptyDictionariesAndHandleBaseType()
    {
        string json = JsonConverterFixture.RoundTrip(type: "Page", json: """{"query":{"key":"value"}}""");
        await Assert.That(value: json).IsEqualTo(expected: """{"count":0,"query":{"key":"value"}}""");
    }

    /// <summary>Опция ignoreEmpty перечисляет ленивую последовательность ровно один раз.</summary>
    [Test]
    [Arguments(values: new object[] { """{"values":[]}""", "{}" })]
    [Arguments(values: new object[] { """{"values":[1,2]}""", """{"values":[1,2]}""" })]
    public async Task IgnoreEmpty_ShouldReadLazySequencesOnlyOnce(string input, string expected)
    {
        string json = JsonConverterFixture.RoundTrip(type: "Batch", json: input);
        await Assert.That(value: json).IsEqualTo(expected: expected);
    }

    /// <summary>Локальные контракты работают при регистрации только корневого конвертера ответа.</summary>
    [Test]
    public async Task LocalContracts_ShouldWorkWithOnlyTheResponseConverterRegistered()
    {
        JsonSerializerOptions options = DockCoreJsonConfigurator.CreateOptions();
        options.Converters.Add(item: JsonConverterFixture.Options().Converters
            .OfType<JsonContractConverter<JsonResponse>>().Single());
        JsonResponse reply = new JsonResponse(Result: ModuleActionResult.ExecutionFailed(
            operation: "test", reason: "offline"));
        string json = JsonSerializer.Serialize(value: reply, options: options);
        JsonResponse? read = JsonSerializer.Deserialize<JsonResponse>(json: json, options: options);
        ModuleActionFailedResult failed = (ModuleActionFailedResult)read!.Result;
        await Assert.That(value: failed.Error)
            .IsEqualTo(expected: new ExecutionFailedError { Operation = "test", Reason = "offline" });

        // У контракта SDK есть обработчик неизвестных кодов, у локального контракта его нет.
        const string Unknown = """{"type":"error","code":"other","message":"unknown"}""";
        Assert.Throws<JsonException>(action: () =>
            JsonSerializer.Deserialize<JsonResponse>(json: Unknown, options: options));
    }

    /// <summary>Внешний контракт использует конвертер подтипа из JsonSerializerOptions.</summary>
    [Test]
    public void ExternalContract_ShouldUseTheConverterFromOptions()
    {
        const string Input = """{"type":"error","code":"other","message":"unknown"}""";
        AgentResponse response = JsonSerializer.Deserialize<AgentResponse>(
            json: Input, options: new JsonSerializerOptions().AddDockCoreJsonContracts()
        )!;

        // Shared получает контракт ModuleError из настроек. У этого потребителя неизвестные коды запрещены.
        JsonSerializerOptions options = JsonConverterFixture.Options().AddDockCoreJsonContracts();
        Assert.Throws<JsonException>(action: () => JsonSerializer.Deserialize<AgentResponse>(
            json: Input, options: options));
        Assert.Throws<JsonException>(action: () => JsonSerializer.Serialize(value: response, options: options));
    }

    /// <summary>Null в расплющиваемом свойстве отклоняется с JsonException при сериализации.</summary>
    [Test]
    public void NullFlattenedValue_ShouldFailWithJsonException()
    {
        JsonResponse reply = new JsonResponse(Result: null!);
        Assert.Throws<JsonException>(action: () =>
            JsonSerializer.Serialize(value: reply, options: JsonConverterFixture.Options()));
    }

    /// <summary>Флаг onlyWhenNested сохраняет соседние поля и порядок аргументов фабрики.</summary>
    [Test]
    [Arguments(values: new object[] { "Pair", """{"count":3,"item":{"kind":"middle","tag":"leaf","number":5}}""" })]
    [Arguments(values: new object[] { "Envelope", """{"count":3,"kind":"middle","tag":"leaf","number":5}""" })]
    public async Task OnlyWhenNested_ShouldKeepSiblingFieldsAndFactoryOrder(string type, string json)
    {
        string output = JsonConverterFixture.RoundTrip(type: type, json: json);
        await Assert.That(value: output).IsEqualTo(expected: json);
    }

    /// <summary>Вне родительского конверта onlyWhenNested оставляет обязательное вложенное свойство.</summary>
    [Test]
    public async Task OnlyWhenNested_ShouldKeepTheRequiredPropertyOutsideTheEnvelope()
    {
        JsonSerializerOptions options = JsonConverterFixture.Options();
        options.PropertyNamingPolicy = JsonNamingPolicy.PascalCase;
        ModuleActionFailedResult failed = ModuleActionResult.ExecutionFailed(operation: "sync", reason: "offline");
        string json = JsonSerializer.Serialize(value: failed, options: options);
        using JsonDocument document = JsonDocument.Parse(json: json);
        JsonProperty property = document.RootElement.EnumerateObject().Single();
        await Assert.That(value: property.Name).IsEqualTo(expected: "Error");
        ModuleActionFailedResult? read = JsonSerializer.Deserialize<ModuleActionFailedResult>(
            json: json, options: options
        );
        await Assert.That(value: read!.Error).IsEqualTo(expected: failed.Error);
        Assert.Throws<JsonException>(action: () => JsonSerializer.Deserialize<ModuleActionFailedResult>(
            json: property.Value.GetRawText(), options: options));
    }

    /// <summary>Внешний вариант расплющивает поля родительского контракта ровно один раз.</summary>
    [Test]
    public async Task ExternalVariant_ShouldIncludeTheParentFieldsOnce()
    {
        JsonSerializerOptions options = JsonConverterFixture.Options();
        JsonResponse reply = new JsonResponse(Result: ModuleActionResult.InvalidPayload(reason: "missing"));
        string json = JsonSerializer.Serialize(value: reply, options: options);
        const string Expected =
            """{"type":"error","code":"invalid_payload","message":"Invalid payload: missing","reason":"missing"}""";
        await Assert.That(value: json).IsEqualTo(expected: Expected);
        JsonResponse? read = JsonSerializer.Deserialize<JsonResponse>(json: json, options: options);
        await Assert.That(value: ((ModuleActionFailedResult)read!.Result).Error)
            .IsEqualTo(expected: new InvalidPayloadError { Reason = "missing" });
    }

    /// <summary>Отсутствие вложенного конвертера вызывает JsonException вместо утечки свойств через рефлексию.</summary>
    [Test]
    public void MissingNestedContract_ShouldNotFallBackToSerializingRuntimeProperties()
    {
        JsonSerializerOptions options = JsonConverterFixture.Options();
        JsonContractConverter<InvalidPayloadError> converter = options.Converters
            .OfType<JsonContractConverter<InvalidPayloadError>>().Single();
        options.Converters.Remove(item: converter);
        JsonResponse reply = new JsonResponse(Result: ModuleActionResult.InvalidPayload(reason: "secret"));
        Assert.Throws<JsonException>(action: () => JsonSerializer.Serialize(value: reply, options: options));
        const string Input = """{"type":"error","code":"invalid_payload","reason":"secret"}""";
        Assert.Throws<JsonException>(action: () => JsonSerializer.Deserialize<JsonResponse>(
            json: Input, options: options));
    }
}
