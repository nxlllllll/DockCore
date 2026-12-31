using System.Text.Json;
using DockCore.Sdk.Modules.Errors;
using DockCore.Sdk.Modules.Results;
using DockCore.Sdk.Serialization;
using DockCore.Shared.Transport;
using DockCore.Tests.Fixtures.Json;

namespace DockCore.Tests.Sdk.Serialization;

/// <summary>Проверяет чтение и запись вариантов из расширений через реальные конвертеры.</summary>
public sealed class JsonExtensionConverterTests
{
    private const string Input = """{"number":7,"code":"CUSTOM"}""";
    private const string Expected = """{"code":"custom","message":"computed","number":7}""";

    /// <summary>Контракт SDK и конкретный вариант выдают один и тот же плоский JSON.</summary>
    [Test]
    [Arguments(values: true)]
    [Arguments(values: false)]
    public async Task ExternalVariant_ShouldIncludeCommonFieldsOnce(bool standalone)
    {
        JsonSerializerOptions options = JsonExtensionFixture.Options();
        Type concrete = JsonExtensionFixture.GetModel(name: "CustomError");
        Type target = typeof(ModuleError);
        if (standalone)
            target = concrete;

        object? result = JsonSerializer.Deserialize(json: Input, returnType: target, options: options);
        await Assert.That(value: result?.GetType()).IsEqualTo(expected: concrete);
        string json = JsonSerializer.Serialize(value: result, inputType: target, options: options);
        await Assert.That(value: json).IsEqualTo(expected: Expected);
    }

    /// <summary>Вложенный ответ агента сохраняет собственные поля ошибки без вложенного error.</summary>
    [Test]
    public async Task FlattenedError_ShouldDispatchThroughSdk()
    {
        JsonSerializerOptions options = JsonExtensionFixture.Options();
        const string Payload = """{"number":7,"type":"error","code":"custom","message":"ignored"}""";
        AgentResponse? result = JsonSerializer.Deserialize<AgentResponse>(json: Payload, options: options);
        string output = JsonSerializer.Serialize(value: result, options: options);
        await Assert.That(value: output).IsEqualTo(expected:
            """{"type":"error","code":"custom","message":"computed","number":7}""");
    }

    /// <summary>Отдельный результат сохраняет вложенный объект error.</summary>
    [Test]
    public async Task StandaloneFailure_ShouldKeepErrorObject()
    {
        JsonSerializerOptions options = JsonExtensionFixture.Options();
        const string Payload = """{"error":{"number":7,"code":"custom"}}""";
        ModuleActionFailedResult? result = JsonSerializer.Deserialize<ModuleActionFailedResult>(
            json: Payload, options: options);
        string output = JsonSerializer.Serialize(value: result, options: options);
        await Assert.That(value: output).IsEqualTo(expected:
            """{"error":{"code":"custom","message":"computed","number":7}}""");
    }

    /// <summary>Внешний вариант может быть родителем локального варианта.</summary>
    [Test]
    [Arguments(values: "ModuleError")]
    [Arguments(values: "GroupError")]
    [Arguments(values: "EntryError")]
    public async Task MultipleLevels_ShouldWriteEachDiscriminatorOnce(string type)
    {
        JsonSerializerOptions options = JsonExtensionFixture.Options();
        Type target = typeof(ModuleError);
        if (type is not nameof(ModuleError))
            target = JsonExtensionFixture.GetModel(name: type);

        const string Payload = """{"number":9,"category":"entry","code":"GROUP"}""";
        object? value = JsonSerializer.Deserialize(json: Payload, returnType: target, options: options);
        Type concrete = JsonExtensionFixture.GetModel(name: "EntryError");
        await Assert.That(value: value?.GetType()).IsEqualTo(expected: concrete);
        string output = JsonSerializer.Serialize(value: value, inputType: target, options: options);
        await Assert.That(value: output).IsEqualTo(expected:
            """{"code":"group","message":"grouped","category":"entry","number":9}""");
    }

    /// <summary>Родитель и вариант используют одни настройки имён свойств.</summary>
    [Test]
    public async Task NamingPolicy_ShouldApplyToBothContracts()
    {
        JsonSerializerOptions options = JsonExtensionFixture.Options();
        options.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseUpper;
        options.PropertyNameCaseInsensitive = true;
        Type target = JsonExtensionFixture.GetModel(name: "CustomError");
        object? value = JsonSerializer.Deserialize(json: Input, returnType: target, options: options);
        string output = JsonSerializer.Serialize(value: value, inputType: target, options: options);
        await Assert.That(value: output).IsEqualTo(expected:
            """{"CODE":"custom","MESSAGE":"computed","NUMBER":7}""");
    }

    /// <summary>Без расширения SDK скрывает поля внешнего контракта.</summary>
    [Test]
    public async Task SdkOnly_ShouldKeepPublicFields()
    {
        JsonSerializerOptions extended = JsonExtensionFixture.Options();
        ModuleError? value = JsonSerializer.Deserialize<ModuleError>(json: Input, options: extended);
        JsonSerializerOptions sdk = DockCoreJsonConfigurator.CreateOptions();
        string output = JsonSerializer.Serialize(value: value, options: sdk);
        await Assert.That(value: output).IsEqualTo(expected: """{"code":"custom","message":"computed"}""");
        ModuleError? restored = JsonSerializer.Deserialize<ModuleError>(json: output, options: sdk);
        await Assert.That(value: restored?.GetType()).IsEqualTo(expected: typeof(ModuleError));
    }

    /// <summary>Совпадение кода не разрешает записать объект неподходящего типа.</summary>
    [Test]
    public void MismatchedType_ShouldFailOnWrite()
    {
        ModuleError? value = JsonSerializer.Deserialize<ModuleError>(
            json: """{"code":"custom","message":"unknown"}""", options: DockCoreJsonConfigurator.CreateOptions());
        JsonSerializerOptions options = JsonExtensionFixture.Options();
        Assert.Throws<JsonException>(action: () => JsonSerializer.Serialize(value: value, options: options));
    }

    /// <summary>Локальный вариант доступен как через родителя, так и через свой тип.</summary>
    [Test]
    [Arguments(values: "Item")]
    [Arguments(values: "Leaf")]
    public async Task LocalVariant_ShouldInheritParentFields(string type)
    {
        JsonSerializerOptions options = JsonExtensionFixture.Options();
        Type target = JsonExtensionFixture.GetModel(name: type);
        const string Payload = """{"kind":"leaf","number":7}""";
        object? value = JsonSerializer.Deserialize(json: Payload, returnType: target, options: options);
        string json = JsonSerializer.Serialize(value: value, inputType: target, options: options);
        await Assert.That(value: json).IsEqualTo(expected: Payload);
    }

    /// <summary>Локальный контракт без IgnoreCase и OnUnknown отклоняет код в другом регистре.</summary>
    [Test]
    public void LocalVariant_ShouldKeepParentComparisonAndUnknownPolicy()
    {
        JsonSerializerOptions options = JsonExtensionFixture.Options();
        Assert.Throws<JsonException>(action: () => JsonSerializer.Deserialize(
            json: """{"kind":"LEAF","number":7}""",
            returnType: JsonExtensionFixture.GetModel(name: "Item"),
            options: options));
    }

    /// <summary>Внешний вариант требует открытого родителя в активных настройках.</summary>
    [Test]
    public void StandaloneVariant_ShouldRejectMissingParent()
    {
        JsonSerializerOptions options = JsonExtensionFixture.Options();
        options.Converters.Remove(item: options.Converters.OfType<JsonContractConverter<ModuleError>>().Single());
        Assert.Throws<JsonException>(action: () => JsonSerializer.Deserialize(
            json: Input, returnType: JsonExtensionFixture.GetModel(name: "CustomError"), options: options));
    }

    /// <summary>Выбранная расширением ошибка проходит проверку обязательных полей.</summary>
    [Test]
    public void MissingVariantField_ShouldNotUseFallback()
    {
        JsonSerializerOptions options = JsonExtensionFixture.Options();
        Assert.Throws<JsonException>(action: () => JsonSerializer.Deserialize<ModuleError>(
            json: """{"code":"custom","message":"forged"}""", options: options));
    }

    /// <summary>Прямая десериализация отклоняет код другого варианта.</summary>
    [Test]
    public void StandaloneVariant_ShouldCheckParentCode()
    {
        JsonSerializerOptions options = JsonExtensionFixture.Options();
        Assert.Throws<JsonException>(action: () => JsonSerializer.Deserialize(
            json: """{"code":"wrong","number":7}""",
            returnType: JsonExtensionFixture.GetModel(name: "CustomError"),
            options: options));
    }

    /// <summary>Незарегистрированный код по-прежнему сохраняет только публичные поля.</summary>
    [Test]
    public async Task UnknownCode_ShouldUseOriginalFallback()
    {
        JsonSerializerOptions options = JsonExtensionFixture.Options();
        const string Payload = """{"code":"other","number":7,"message":"public"}""";
        ModuleError? result = JsonSerializer.Deserialize<ModuleError>(json: Payload, options: options);
        string output = JsonSerializer.Serialize(value: result, options: options);
        await Assert.That(value: output).IsEqualTo(expected: """{"code":"other","message":"public"}""");
    }
}
