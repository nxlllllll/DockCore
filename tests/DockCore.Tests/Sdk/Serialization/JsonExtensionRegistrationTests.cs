using System.Text.Json;
using System.Text.Json.Serialization;
using DockCore.Sdk.Modules.Errors;
using DockCore.Sdk.Serialization;
using DockCore.Shared;
using DockCore.Tests.Fixtures.Json;
using DockCore.Tests.Fixtures.Modules;
using Microsoft.Extensions.DependencyInjection;

namespace DockCore.Tests.Sdk.Serialization;

/// <summary>Проверяет совместную регистрацию независимо скомпилированных расширений.</summary>
public sealed class JsonExtensionRegistrationTests
{
    private const string Custom = """{"code":"custom","number":7,"message":"fallback"}""";
    private const string Other = """{"code":"other","value":8,"message":"fallback"}""";

    private static readonly Lazy<Action<JsonSerializerOptions>> Another =
        new Lazy<Action<JsonSerializerOptions>>(
            valueFactory: () => JsonExtensionFixture.CompilePlugin(name: "OtherError", code: "other")
        );

    private static readonly Lazy<Action<JsonSerializerOptions>> Conflict =
        new Lazy<Action<JsonSerializerOptions>>(
            valueFactory: () => JsonExtensionFixture.CompilePlugin(name: "ConflictingError", code: "CUSTOM")
        );

    private static readonly Lazy<Action<JsonSerializerOptions>> Legacy =
        new Lazy<Action<JsonSerializerOptions>>(
            valueFactory: () => JsonExtensionFixture.CompilePlugin(name: "LegacyPlugin", code: "legacy", shared: true)
        );

    /// <summary>Порядок регистрации сборок не влияет на доступные варианты.</summary>
    [Test]
    [Arguments(values: true)]
    [Arguments(values: false)]
    public async Task Registration_ShouldCombineIndependentPlugins(bool sdkFirst)
    {
        JsonSerializerOptions options = new JsonSerializerOptions();
        if (sdkFirst)
            options.AddDockCoreJsonContracts();

        JsonExtensionFixture.Register(options: options);
        Another.Value(obj: options);
        if (!sdkFirst)
            options.AddDockCoreJsonContracts();

        await Assert.That(value: ReadType(options: options, json: Custom)).IsEqualTo(expected: "CustomError");
        await Assert.That(value: ReadType(options: options, json: Other)).IsEqualTo(expected: "OtherError");
    }

    /// <summary>Общий экземпляр настроек нельзя частично изменить при конфликте кодов.</summary>
    [Test]
    [Arguments(values: true)]
    [Arguments(values: false)]
    public async Task DuplicateKey_ShouldFailBeforeChangingOptions(bool reverse)
    {
        JsonSerializerOptions options = DockCoreJsonConfigurator.CreateOptions();
        Action<JsonSerializerOptions> first = JsonExtensionFixture.Register;
        Action<JsonSerializerOptions> second = Conflict.Value;
        if (reverse)
        {
            first = Conflict.Value;
            second = JsonExtensionFixture.Register;
        }

        first(obj: options);
        JsonConverter[] before = options.Converters.ToArray();
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(action: () => second(obj: options));
        await Assert.That(value: error.Message).Contains(expected: nameof(ModuleError));
        await Assert.That(value: error.Message).Contains(expected: "CustomError");
        await Assert.That(value: error.Message).Contains(expected: "ConflictingError");
        await Assert.That(value: options.Converters.SequenceEqual(second: before)).IsTrue();
        string payload = """{"code":"custom","number":7,"value":8}""";
        string expected = "CustomError";
        if (reverse)
            expected = "ConflictingError";

        await Assert.That(value: ReadType(options: options, json: payload)).IsEqualTo(expected: expected);
    }

    /// <summary>Новая версия родителя может занять код уже скомпилированного расширения.</summary>
    [Test]
    public async Task UpdatedParent_ShouldRejectConflictWithLocalVariant()
    {
        JsonSerializerOptions options = new JsonSerializerOptions();
        JsonExtensionFixture.RegisterUpdatedParent(options: options);
        JsonConverter[] before = options.Converters.ToArray();
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            action: () => JsonExtensionFixture.Register(options: options));
        await Assert.That(value: error.Message).Contains(expected: "custom");
        await Assert.That(value: error.Message).Contains(expected: "CustomError");
        await Assert.That(value: options.Converters.SequenceEqual(second: before)).IsTrue();
    }

    /// <summary>Один тип с разными кодами у родителя и плагина конфликтует в обоих порядках.</summary>
    [Test]
    [Arguments(values: true)]
    [Arguments(values: false)]
    public async Task UpdatedParent_ShouldRejectLocalTypeWithDifferentCode(bool parentFirst)
    {
        JsonSerializerOptions options = new JsonSerializerOptions();
        Action<JsonSerializerOptions> first = JsonExtensionFixture.RegisterUpdatedParent;
        Action<JsonSerializerOptions> second = Legacy.Value;
        if (!parentFirst)
            (first, second) = (second, first);

        first(obj: options);
        JsonConverter[] before = options.Converters.ToArray();
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(action: () => second(obj: options));
        await Assert.That(value: error.Message).Contains(expected: nameof(SharedPluginError));
        await Assert.That(value: error.Message).Contains(expected: "legacy");
        await Assert.That(value: options.Converters.SequenceEqual(second: before)).IsTrue();
    }

    /// <summary>Родитель в конце списка должен увидеть оба варианта одного типа.</summary>
    [Test]
    public async Task Registration_ShouldRejectConflictingVariantsBeforeTheirParent()
    {
        JsonSerializerOptions local = new JsonSerializerOptions();
        JsonExtensionFixture.RegisterUpdatedParent(options: local);
        JsonSerializerOptions plugin = new JsonSerializerOptions();
        Legacy.Value(obj: plugin);
        JsonConverter variant = local.Converters.Single(predicate: item => item.Type == typeof(SharedPluginError));
        JsonConverter parent = local.Converters.Single(predicate: item => item.Type == typeof(ModuleError));

        JsonSerializerOptions options = new JsonSerializerOptions();
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(action: () =>
            DockCoreJsonConfigurator.RegisterContracts(
                options: options, converters: [variant, plugin.Converters.Single(), parent]));

        await Assert.That(value: error.Message).Contains(expected: "legacy");
        await Assert.That(value: options.Converters).IsEmpty();
    }

    /// <summary>Явный конвертер модели сохраняет приоритет при обновлении родителя.</summary>
    [Test]
    [Arguments(values: true)]
    [Arguments(values: false)]
    public async Task Registration_ShouldKeepUserConverterForPluginType(bool updatedParent)
    {
        JsonSerializerOptions options = new JsonSerializerOptions(options: JsonSerializerOptions.Default);
        JsonConverter custom = JsonSerializerOptions.Default.GetTypeInfo<SharedPluginError>().Converter;
        options.Converters.Add(item: custom);
        if (updatedParent)
            JsonExtensionFixture.RegisterUpdatedParent(options: options);
        else
            DockCoreJsonConfigurator.Configure(options: options);

        JsonConverter[] before = options.Converters.ToArray();

        Legacy.Value(obj: options);

        await Assert.That(value: options.Converters.SequenceEqual(second: before)).IsTrue();
        JsonConverter active = options.GetTypeInfo<SharedPluginError>().Converter;
        await Assert.That(value: active).IsSameReferenceAs(expected: custom);
    }

    /// <summary>При поздней регистрации SDK конфликт выявляется до изменения настроек.</summary>
    [Test]
    public async Task ParentRegisteredLast_ShouldValidatePendingVariantsAtomically()
    {
        JsonSerializerOptions options = new JsonSerializerOptions();
        JsonExtensionFixture.Register(options: options);
        Conflict.Value(obj: options);
        JsonConverter[] before = options.Converters.ToArray();
        Assert.Throws<InvalidOperationException>(action: () => DockCoreJsonConfigurator.Configure(options: options));
        await Assert.That(value: options.Converters.SequenceEqual(second: before)).IsTrue();
        await Assert.That(value: options.PropertyNamingPolicy).IsNull();
    }

    /// <summary>Два плагина не могут задать разные коды одной модели.</summary>
    [Test]
    public async Task DuplicateType_ShouldRejectAnotherMapping()
    {
        JsonSerializerOptions options = DockCoreJsonConfigurator.CreateOptions();
        JsonExtensionFixture.CompilePlugin(name: "SharedOne", code: "shared", shared: true)(obj: options);
        JsonConverter[] before = options.Converters.ToArray();
        Action<JsonSerializerOptions> second =
            JsonExtensionFixture.CompilePlugin(name: "SharedTwo", code: "alternate", shared: true);
        Assert.Throws<InvalidOperationException>(action: () => second(obj: options));
        await Assert.That(value: options.Converters.SequenceEqual(second: before)).IsTrue();
    }

    /// <summary>Удаление варианта из копии настроек не должно раскрывать его поля.</summary>
    [Test]
    public async Task RemovedVariant_ShouldUseFallbackOnlyInCopy()
    {
        JsonSerializerOptions original = JsonExtensionFixture.Options();
        JsonSerializerOptions copy = new JsonSerializerOptions(options: original);
        Type type = JsonExtensionFixture.GetModel(name: "CustomError");
        copy.Converters.Remove(item: copy.Converters.Single(predicate: converter => converter.Type == type));
        await Assert.That(value: ReadType(options: copy, json: Custom)).IsEqualTo(expected: nameof(ModuleError));
        await Assert.That(value: ReadType(options: original, json: Custom)).IsEqualTo(expected: "CustomError");
    }

    /// <summary>При повторном добавлении тех же сборок конвертеры остаются прежними.</summary>
    [Test]
    public async Task RepeatedRegistration_ShouldReuseBoundParent()
    {
        JsonSerializerOptions options = JsonExtensionFixture.Options();
        JsonConverter parent = options.Converters.OfType<JsonContractConverter<ModuleError>>().Single();
        int count = options.Converters.Count;
        JsonExtensionFixture.Register(options: options);
        options.AddDockCoreJsonContracts();
        await Assert.That(value: options.Converters.Count).IsEqualTo(expected: count);
        await Assert.That(value: options.Converters.OfType<JsonContractConverter<ModuleError>>().Single())
            .IsSameReferenceAs(expected: parent);
        await Assert.That(value: ReadType(options: options, json: Custom)).IsEqualTo(expected: "CustomError");
    }

    /// <summary>Копия настроек наследует доступные варианты и может независимо добавить ещё один.</summary>
    [Test]
    public async Task Copy_ShouldKeepExistingVariantsAndIsolateNewOnes()
    {
        JsonSerializerOptions original = JsonExtensionFixture.Options();
        original.MakeReadOnly();
        JsonSerializerOptions copy = new JsonSerializerOptions(options: original);
        Another.Value(obj: copy);

        await Assert.That(value: ReadType(options: copy, json: Custom)).IsEqualTo(expected: "CustomError");
        await Assert.That(value: ReadType(options: copy, json: Other)).IsEqualTo(expected: "OtherError");
        await Assert.That(value: ReadType(options: original, json: Other)).IsEqualTo(expected: nameof(ModuleError));
        await Assert.That(value: ReadType(options: original, json: Custom)).IsEqualTo(expected: "CustomError");
    }

    /// <summary>Регистрация в одном контейнере не открывает варианты в другом.</summary>
    [Test]
    public async Task ServiceProviders_ShouldIsolateExtensions()
    {
        ServiceCollection first = new ServiceCollection();
        first.AddDockCoreJsonContracts();
        first.Configure<JsonSerializerOptions>(configureOptions: JsonExtensionFixture.Register);
        using ServiceProvider extended = first.BuildServiceProvider();
        using ServiceProvider standard = new ServiceCollection().AddDockCoreJsonContracts().BuildServiceProvider();
        JsonSerializerOptions left = extended.GetRequiredService<JsonSerializerOptions>();
        JsonSerializerOptions right = standard.GetRequiredService<JsonSerializerOptions>();
        await Assert.That(value: ReadType(options: left, json: Custom)).IsEqualTo(expected: "CustomError");
        await Assert.That(value: ReadType(options: right, json: Custom)).IsEqualTo(expected: nameof(ModuleError));
    }

    private static string ReadType(JsonSerializerOptions options, string json)
        => JsonSerializer.Deserialize<ModuleError>(json: json, options: options)!.GetType().Name;
}
