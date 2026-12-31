using System.Text.Json;
using DockCore.Sdk.Modules.Errors;
using DockCore.Tests.Fixtures.Json;

namespace DockCore.Tests.Sdk.Serialization;

/// <summary>Проверяет имена полей контракта с активными настройками сериализатора.</summary>
public sealed class JsonPropertyNameTests
{
    private const string Distinct = """{"Id":1,"id":2}""";

    /// <summary>Чтение отклоняет неоднозначный контракт до обработки значений.</summary>
    [Test]
    [Arguments(values: "RequiredKey")]
    [Arguments(values: "OptionalKey")]
    public async Task Read_ShouldRejectAmbiguousKeys(string type)
    {
        Type model = JsonConverterFixture.GetModel(type: type);
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(action: () =>
            JsonSerializer.Deserialize(
                json: """{"id":1,"id":2}""", returnType: model, options: JsonConverterFixture.Options()));
        await Assert.That(value: error.Message).Contains(expected: type);
        await Assert.That(value: error.Message).Contains(expected: "Id");
        await Assert.That(value: error.Message).Contains(expected: "Value");
        await Assert.That(value: error.Message).Contains(expected: "'id'");
    }

    /// <summary>Копия настроек с общей регистрацией заново проверяет имена перед записью.</summary>
    [Test]
    [Arguments(values: true)]
    [Arguments(values: false)]
    public async Task Write_ShouldCheckEachOptionsInstance(bool camelCase)
    {
        JsonSerializerOptions original = JsonConverterFixture.Options();
        original.PropertyNamingPolicy = null;
        Type model = JsonConverterFixture.GetModel(type: "RequiredKey");
        object value = JsonSerializer.Deserialize(json: Distinct, returnType: model, options: original)!;
        JsonSerializerOptions copy = new JsonSerializerOptions(options: original);
        if (camelCase)
            copy.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        else
            copy.PropertyNameCaseInsensitive = true;

        Assert.Throws<InvalidOperationException>(action: () =>
            JsonSerializer.Serialize(value: value, inputType: model, options: copy));
        string json = JsonSerializer.Serialize(value: value, inputType: model, options: original);
        await Assert.That(value: json).IsEqualTo(expected: Distinct);
    }

    /// <summary>После переименования читаем и пишем оба значения, вычисляя имя один раз.</summary>
    [Test]
    public async Task RoundTrip_ShouldCacheImplicitNamesAndKeepExplicitNames()
    {
        JsonSerializerOptions options = JsonConverterFixture.Options();
        RecordingNamingPolicy policy = new RecordingNamingPolicy(property: "Id", replacement: "key");
        options.PropertyNamingPolicy = policy;
        const string Input = """{"key":1,"id":2}""";
        string json = JsonConverterFixture.RoundTrip(type: "OptionalKey", json: Input, options: options);
        await Assert.That(value: json).IsEqualTo(expected: Input);
        await Assert.That(value: policy.Calls).IsEqualTo(expected: 1);
    }

    /// <summary>Поля дочернего объекта пересекаются с родителем только при разворачивании.</summary>
    [Test]
    public async Task Flatten_ShouldDistinguishStandaloneAndNestedNames()
    {
        JsonSerializerOptions options = JsonConverterFixture.Options();
        options.PropertyNamingPolicy = new RecordingNamingPolicy(property: "Number", replacement: "count");
        const string Input = """{"count":3,"item":{"kind":"middle","tag":"leaf","count":5}}""";
        string json = JsonConverterFixture.RoundTrip(type: "Pair", json: Input, options: options);
        await Assert.That(value: json).IsEqualTo(expected: Input);
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(action: () =>
            JsonConverterFixture.RoundTrip(type: "Envelope", json: "{}", options: options));
        await Assert.That(value: error.Message).Contains(expected: "Count");
        await Assert.That(value: error.Message).Contains(expected: "Number");
    }

    /// <summary>Поле внешнего варианта не может занять имя дискриминатора SDK.</summary>
    [Test]
    [Arguments(values: true)]
    [Arguments(values: false)]
    public async Task Extension_ShouldCheckParentDiscriminator(bool standalone)
    {
        JsonSerializerOptions options = JsonExtensionFixture.Options();
        options.PropertyNamingPolicy = new RecordingNamingPolicy(property: "Number", replacement: "code");
        Type type = typeof(ModuleError);
        if (standalone)
            type = JsonExtensionFixture.GetModel(name: "CustomError");

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(action: () =>
            JsonSerializer.Deserialize(json: """{"code":"custom"}""", returnType: type, options: options));
        await Assert.That(value: error.Message).Contains(expected: "Code");
        await Assert.That(value: error.Message).Contains(expected: "Number");
    }
}
