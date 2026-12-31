using System.Text.Json;
using DockCore.Tests.Fixtures.Json;

namespace DockCore.Tests.Results;

/// <summary>Проверяет автоматическую регистрацию результатов в сборке потребителя.</summary>
public sealed class ResultJsonGeneratorTests
{
    /// <summary>Маркер определяет ветку независимо от порядка типов в объявлении union.</summary>
    [Test]
    public async Task Success_ShouldFlattenThePayloadAndAllowItsOwnCode()
    {
        const string Input = """{"values":["a","b"],"status":"success","code":0}""";
        string json = JsonConverterFixture.RoundTrip(type: "LookupResult", json: Input);
        await Assert.That(value: json).IsEqualTo(expected:
            """{"status":"success","code":0,"values":["a","b"]}""");
    }

    /// <summary>Ветка успеха проверяет обязательные поля по контракту данных.</summary>
    [Test]
    [Arguments(values: """{"status":"success","code":0}""")]
    [Arguments(values: """{"status":"success","code":0,"values":null}""")]
    [Arguments(values: """{"status":"success","code":0,"code":1,"values":[]}""")]
    public void Success_ShouldRejectInvalidPayload(string json)
        => Assert.Throws<JsonException>(action: () =>
            JsonConverterFixture.RoundTrip(type: "LookupResult", json: json));

    /// <summary>Поля успешного ответа не могут перекрыть статус.</summary>
    [Test]
    public void Success_ShouldRejectStatusNameCollision()
    {
        JsonSerializerOptions options = JsonConverterFixture.Options();
        options.PropertyNamingPolicy = new RecordingNamingPolicy(property: "Values", replacement: "status");
        Assert.Throws<InvalidOperationException>(action: () => JsonConverterFixture.RoundTrip(
            type: "LookupResult", json: """{"status":"success"}""", options: options));
    }

    /// <summary>Явный контракт объединения имеет приоритет над автоматическим.</summary>
    [Test]
    public async Task ExplicitContract_ShouldOwnTheResultFormat()
    {
        string json = JsonConverterFixture.RoundTrip(type: "ExplicitResult", json: "{}");
        await Assert.That(value: json).IsEqualTo(expected: "{}");
    }

    /// <summary>Автоматический конвертер требует однозначных вариантов с контрактами.</summary>
    [Test]
    [Arguments(values: "AmbiguousResult")]
    [Arguments(values: "PlainUnion")]
    [Arguments(values: "UnmappedResult")]
    public async Task MissingMapping_ShouldSkipAutomaticRegistration(string type)
    {
        Type target = JsonConverterFixture.GetModel(type: type);
        bool registered = JsonConverterFixture.Options().Converters.Any(
            predicate: converter => converter.CanConvert(typeToConvert: target));
        await Assert.That(value: registered).IsFalse();
    }
}
