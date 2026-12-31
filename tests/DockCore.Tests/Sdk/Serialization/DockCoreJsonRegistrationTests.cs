using System.Text.Json;
using System.Text.Json.Serialization;
using DockCore.Sdk.Modules.Errors;
using DockCore.Sdk.Modules.Results;
using DockCore.Sdk.Serialization;
using DockCore.Shared;
using DockCore.Shared.Transport;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace DockCore.Tests.Sdk.Serialization;

/// <summary>Проверяет регистрацию контрактов SDK и транспорта в приложении и без DI.</summary>
public sealed class DockCoreJsonRegistrationTests
{
    /// <summary>Модели транспорта и ошибок не требуют атрибута JsonConverter на типе.</summary>
    [Test]
    public async Task Models_ShouldNotRequireConverterAttributes()
    {
        foreach (Type model in new[] { typeof(AgentResponse), typeof(ModuleError) })
        {
            await Assert.That(value: model.IsDefined(attributeType: typeof(JsonConverterAttribute), inherit: false))
                .IsFalse();
        }

        JsonSerializerOptions sdk = DockCoreJsonConfigurator.CreateOptions();
        await Assert.That(value: sdk.Converters.OfType<JsonContractConverter<AgentResponse>>()).IsEmpty();
    }

    /// <summary>Повторный вызов AddDockCoreJsonContracts регистрирует каждый контракт ровно один раз.</summary>
    [Test]
    public async Task RepeatedRegistration_ShouldAddEachSharedContractOnce()
    {
        JsonSerializerOptions options = new JsonSerializerOptions();
        options.AddDockCoreJsonContracts().AddDockCoreJsonContracts();
        await Assert.That(value: options.Converters.OfType<JsonContractConverter<ModuleError>>().Count())
            .IsEqualTo(expected: 1);
        await Assert.That(value: options.Converters.OfType<JsonContractConverter<AgentResponse>>().Count())
            .IsEqualTo(expected: 1);
        await Assert.That(value: options.Converters.OfType<JsonContractConverter<ModuleActionFailedResult>>().Count())
            .IsEqualTo(expected: 1);
        await Assert.That(value: options.Converters.OfType<JsonContractConverter<ModuleActionSuccessResult>>().Count())
            .IsEqualTo(expected: 1);
    }

    /// <summary>DI-контейнер выдаёт один экземпляр опций и поддерживает прямую и плоскую формы ошибки.</summary>
    [Test]
    public async Task Services_ShouldExposeTheSameOptionsAndPreserveBothFailureShapes()
    {
        ServiceCollection services = new ServiceCollection();
        services.AddDockCoreJsonContracts().AddDockCoreJsonContracts();
        using ServiceProvider provider = services.BuildServiceProvider();
        JsonSerializerOptions options = provider.GetRequiredService<JsonSerializerOptions>();
        await Assert.That(value: ReferenceEquals(
            objA: options, objB: provider.GetRequiredService<IOptions<JsonSerializerOptions>>().Value
        )).IsTrue();

        ModuleActionFailedResult failed = ModuleActionResult.InvalidPayload(reason: "missing");
        const string DirectJson =
            """{"error":{"code":"invalid_payload","message":"Invalid payload: missing","reason":"missing"}}""";
        const string FlatJson =
            """{"type":"error","code":"invalid_payload","message":"Invalid payload: missing","reason":"missing"}""";
        string direct = JsonSerializer.Serialize(value: failed, options: options);
        await Assert.That(value: direct).IsEqualTo(expected: DirectJson);
        ModuleActionFailedResult? restored = JsonSerializer.Deserialize<ModuleActionFailedResult>(
            json: direct, options: options
        );
        await Assert.That(value: restored!.Error).IsEqualTo(expected: failed.Error);

        string flat = JsonSerializer.Serialize(value: new AgentResponse(result: failed), options: options);
        await Assert.That(value: flat).IsEqualTo(expected: FlatJson);
        AgentResponse? response = JsonSerializer.Deserialize<AgentResponse>(json: flat, options: options);
        await Assert.That(value: ((ModuleActionFailedResult)response!.Result).Error).IsEqualTo(expected: failed.Error);
        Assert.Throws<JsonException>(action: () =>
            JsonSerializer.Deserialize<ModuleActionFailedResult>(json: flat, options: options));
    }

    /// <summary>AddDockCoreDefaults подключает транспортные JSON-контракты в хосте.</summary>
    [Test]
    public async Task HostDefaults_ShouldIncludeTransportContracts()
    {
        HostApplicationBuilder builder = Host.CreateApplicationBuilder();
        builder.AddDockCoreDefaults();
        using IHost host = builder.Build();
        JsonSerializerOptions options = host.Services.GetRequiredService<JsonSerializerOptions>();
        const string Input = """{"type":"error","code":"plugin","message":"public","secret":"local"}""";
        AgentResponse? response = JsonSerializer.Deserialize<AgentResponse>(json: Input, options: options);
        string json = JsonSerializer.Serialize(value: response, options: options);
        await Assert.That(value: json).IsEqualTo(expected: """{"type":"error","code":"plugin","message":"public"}""");
    }
}
