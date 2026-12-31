using System.Reflection;
using System.Text.Json;
using DockCore.Tests.Fixtures.Json;

namespace DockCore.Tests.Sdk.Serialization;

/// <summary>Проверяет выбор контракта для поля с более конкретным типом свойства.</summary>
public sealed class JsonFieldTypeTests
{
    private const string Source = """
        #nullable enable
        using System.Text.Json;
        using DockCore.Sdk.Modules.Errors;
        using DockCore.Sdk.Serialization;
        using DockCore.Tests.Fixtures.Modules;

        namespace Consumer;

        public abstract record Report(string Kind, SharedPluginError Common);

        public sealed record PluginReport(SharedPluginError Required, SharedPluginError? Optional)
            : Report(Kind: "plugin", Common: Required)
        {
            public SharedPluginError Written => Required;
        }

        sealed partial class ReportContract : JsonContract<Report>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Discriminator(property: static x => x.Kind)
                    .Write<ModuleError>(property: static x => x.Common)
                    .On<PluginReport>(value: "plugin");
        }

        sealed partial class PluginReportContract : JsonContract<PluginReport>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Write<ModuleError>(property: static x => x.Written)
                    .Required<ModuleError>(property: static x => x.Required)
                    .Optional<ModuleError>(property: static x => x.Optional)
                    .Create(factory: static f => new PluginReport(
                        Required: (SharedPluginError)f.Get<ModuleError>(name: nameof(PluginReport.Required)),
                        Optional: (SharedPluginError?)f.Get<ModuleError?>(name: nameof(PluginReport.Optional))));
        }

        public sealed record PluginResult(SharedPluginError Error);
        public sealed record Envelope(PluginResult Result);

        public interface IFailure
        {
            SharedPluginError Error { get; }
        }

        public sealed record ExplicitFailure(SharedPluginError Reason) : IFailure
        {
            SharedPluginError IFailure.Error => Reason;
        }

        sealed class FailureFields : JsonFragment<IFailure>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Flatten<ModuleError>(property: static x => x.Error, onlyWhenNested: true).Build();
        }

        sealed partial class ExplicitFailureContract : JsonContract<ExplicitFailure>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Include<FailureFields>()
                    .Create<Fields>(factory: static f => new ExplicitFailure(Reason: (SharedPluginError)f.Error));
        }

        sealed partial class PluginResultContract : JsonContract<PluginResult>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Flatten<ModuleError>(property: static x => x.Error, onlyWhenNested: true)
                    .Create<Fields>(factory: static f => new PluginResult(Error: (SharedPluginError)f.Error));
        }

        sealed partial class EnvelopeContract : JsonContract<Envelope>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Flatten(property: static x => x.Result)
                    .Create<Fields>(factory: static f => new Envelope(Result: f.Result));
        }

        public static class Example
        {
            public static JsonElement SerializeReport()
            {
                SharedPluginError error = new SharedPluginError(Value: 42);
                Report report = new PluginReport(Required: error, Optional: error);
                return Serialize(value: report);
            }

            public static JsonElement SerializeResult()
                => Serialize(value: new PluginResult(Error: new SharedPluginError(Value: 42)));

            public static JsonElement SerializeExplicitFailure()
                => Serialize(value: new ExplicitFailure(Reason: new SharedPluginError(Value: 42)));

            public static JsonElement SerializeEnvelope()
                => Serialize(value: new Envelope(Result: new PluginResult(Error: new SharedPluginError(Value: 42))));

            private static JsonElement Serialize<T>(T value)
            {
                JsonSerializerOptions options = DockCoreJsonConfigurator.CreateOptions();
                DockCore.Generated.JsonContractRegistry.Register(options: options);
                return JsonSerializer.SerializeToElement(value: value, options: options);
            }
        }
        """;

    private static readonly Lazy<Assembly> Consumer = new Lazy<Assembly>(
        valueFactory: () => JsonConverterFixture.Compile(source: Source, assemblyName: "FieldTypes")
    );
    private static readonly Lazy<JsonElement> Report = new Lazy<JsonElement>(
        valueFactory: () => Serialize(method: "SerializeReport")
    );

    /// <summary>Без расширения SDK сохраняет только публичные поля ошибки.</summary>
    [Test]
    [Arguments(values: "written")]
    [Arguments(values: "required")]
    [Arguments(values: "optional")]
    [Arguments(values: "common")]
    public async Task ExplicitModuleError_ShouldExcludePluginDetails(string property)
    {
        await AssertPublicErrorAsync(error: Report.Value.GetProperty(propertyName: property));
    }

    /// <summary>Отдельный результат сохраняет выбранный тип вложенного свойства.</summary>
    [Test]
    [Arguments(values: "SerializeResult")]
    [Arguments(values: "SerializeExplicitFailure")]
    public async Task Flatten_Standalone_ShouldExcludePluginDetails(string method)
    {
        JsonElement result = Serialize(method: method);
        JsonProperty property = result.EnumerateObject().Single();
        await Assert.That(value: property.Name).IsEqualTo(expected: "error");
        await AssertPublicErrorAsync(error: property.Value);
    }

    /// <summary>Внутри обёртки публичные поля ошибки записываются на верхнем уровне.</summary>
    [Test]
    public async Task Flatten_Nested_ShouldExcludePluginDetails()
    {
        await AssertPublicErrorAsync(error: Serialize(method: "SerializeEnvelope"));
    }

    private static async Task AssertPublicErrorAsync(JsonElement error)
    {
        string[] names = error.EnumerateObject().Select(selector: static field => field.Name).ToArray();
        await Assert.That(value: names).IsEquivalentTo(expected: ["code", "message"]);
        await Assert.That(value: error.GetProperty(propertyName: "code").GetString()).IsEqualTo(expected: "shared");
        await Assert.That(value: error.GetProperty(propertyName: "message").GetString()).IsEqualTo(expected: "shared");
    }

    private static JsonElement Serialize(string method)
    {
        var serialize = Consumer.Value.GetType(name: "Consumer.Example", throwOnError: true)!
            .GetMethod(name: method)!.CreateDelegate<Func<JsonElement>>();
        return serialize();
    }
}
