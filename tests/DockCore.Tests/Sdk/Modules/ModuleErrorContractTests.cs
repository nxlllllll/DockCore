using System.Text.Json;
using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Modules.Errors;
using DockCore.Sdk.Serialization;
using DockCore.Tests.Fixtures.Modules;

namespace DockCore.Tests.Sdk.Modules;

/// <summary>Проверяет границу между общими полями ошибки и полями конкретных вариантов.</summary>
public sealed class ModuleErrorContractTests
{
    /// <summary>Пользовательский код ошибки плагина перекрывает встроенный и не раскрывает локальные поля.</summary>
    [Test]
    public async Task PluginCode_ShouldOverrideTheBuiltInCodeAndKeepInheritedDetailsLocal()
    {
        ModuleError error = new CustomExecutionFailedError { Operation = "private", Reason = "offline" };
        await Assert.That(value: error.Code).IsEqualTo(expected: "plugin.execution");
        JsonElement json = JsonSerializer.SerializeToElement(
            value: error, options: DockCoreJsonConfigurator.CreateOptions()
        );
        await Assert.That(value: json.EnumerateObject().Select(selector: static field => field.Name))
            .IsEquivalentTo(expected: ["code", "message"]);
        await Assert.That(value: json.GetProperty(propertyName: "code").GetString()).IsEqualTo(expected: error.Code);
        await Assert.That(value: json.GetRawText()).DoesNotContain(expected: "private");
    }

    /// <summary>Повторная настройка опций SDK регистрирует конвертер для каждой ошибки ровно один раз.</summary>
    [Test]
    public async Task SdkOptions_ShouldRegisterEachErrorContractOnce()
    {
        JsonSerializerOptions options = DockCoreJsonConfigurator.CreateOptions();
        DockCoreJsonConfigurator.Configure(options: options);

        Type[] types = options.Converters.Select(selector: static converter => converter.Type)
            .OfType<Type>()
            .Where(predicate: static type => type.IsAssignableTo(targetType: typeof(ModuleError)))
            .ToArray();
        await Assert.That(value: types).IsEquivalentTo(expected:
        [
            typeof(ModuleError),
            typeof(ConfirmationRequiredError),
            typeof(ExecutionFailedError),
            typeof(InvalidPayloadError),
            typeof(UnknownCommandError),
        ]);
    }

    /// <summary>Известная ошибка модуля проходит полный цикл JSON-сериализации без ручной регистрации.</summary>
    [Test]
    public async Task SdkOptions_ShouldRoundTripKnownErrorWithoutManualRegistration()
    {
        JsonSerializerOptions options = DockCoreJsonConfigurator.CreateOptions();
        ModuleError error = new UnknownCommandError { Command = "restart", ModuleId = new ModuleId(Value: "system") };
        string json = JsonSerializer.Serialize(value: error, options: options);
        ModuleError? restored = JsonSerializer.Deserialize<ModuleError>(json: json, options: options);
        await Assert.That(value: restored).IsEqualTo(expected: error);
    }

    /// <summary>Идентификатор модуля можно опустить, но нельзя передать пустой строкой.</summary>
    [Test]
    public void UnknownCommand_ShouldRejectBlankModuleId()
    {
        const string Input = """{"code":"unknown_command","command":"restart","moduleId":" "}""";
        JsonSerializerOptions options = DockCoreJsonConfigurator.CreateOptions();
        Assert.Throws<JsonException>(action: () =>
            JsonSerializer.Deserialize<ModuleError>(json: Input, options: options));
    }

    /// <summary>При сериализации конкретного типа ошибки поля code и message сохраняются.</summary>
    [Test]
    public async Task ConcreteType_ShouldRetainCodeAndMessageOutsideTheFlatContract()
    {
        JsonSerializerOptions options = DockCoreJsonConfigurator.CreateOptions();
        InvalidPayloadError error = new InvalidPayloadError { Reason = "missing", FieldName = "name" };
        JsonElement json = JsonSerializer.SerializeToElement(value: error, options: options);
        string[] fields = json.EnumerateObject().Select(selector: static property => property.Name).ToArray();
        await Assert.That(value: fields).IsEquivalentTo(expected: ["code", "message", "reason", "fieldName"]);
        await Assert.That(value: json.GetProperty(propertyName: "code").GetString()).IsEqualTo(expected: error.Code);
        await Assert.That(value: json.GetProperty(propertyName: "message").GetString())
            .IsEqualTo(expected: error.Message);
    }

    /// <summary>Известный вариант ошибки вычисляет своё сообщение и сохраняет опциональные поля.</summary>
    [Test]
    public async Task KnownVariant_ShouldComputeMessageAndPreserveItsOptionalField()
    {
        const string Input = """
            {"message":"untrusted","fieldName":"name","code":"INVALID_PAYLOAD","reason":"missing"}
            """;
        JsonSerializerOptions options = DockCoreJsonConfigurator.CreateOptions();
        ModuleError? error = JsonSerializer.Deserialize<ModuleError>(json: Input, options: options);
        InvalidPayloadError expected = new InvalidPayloadError { Reason = "missing", FieldName = "name" };
        await Assert.That(value: error).IsEqualTo(expected: expected);
        await Assert.That(value: error!.Message).IsEqualTo(expected: expected.Message);
    }

    /// <summary>Неизвестный вариант ошибки сохраняет исходный регистр кода и отбрасывает лишние поля.</summary>
    [Test]
    public async Task UnknownVariant_ShouldRetainOriginalCodeAndDropExtraFields()
    {
        const string Input = """{"details":{"trace":"secret"},"message":"failed","code":"Plugin.MixedCase"}""";
        JsonSerializerOptions options = DockCoreJsonConfigurator.CreateOptions();
        ModuleError? error = JsonSerializer.Deserialize<ModuleError>(json: Input, options: options);
        await Assert.That(value: error).IsTypeOf<ModuleError>();
        string json = JsonSerializer.Serialize(value: error, options: options);
        await Assert.That(value: json).IsEqualTo(expected: """{"code":"Plugin.MixedCase","message":"failed"}""");
    }
}
