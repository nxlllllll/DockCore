using System.Text.Json;
using DockCore.Tests.Fixtures.Json;
using DockCore.Tests.Infrastructure;
using Microsoft.CodeAnalysis;

namespace DockCore.Tests.Sdk.Serialization;

/// <summary>Проверяет описание JSON-контрактов из кода потребителя SDK.</summary>
public sealed class JsonContractTests
{
    /// <summary>Расширение может добавлять варианты, но не менять правила родителя.</summary>
    [Test]
    [Arguments(values: [".IgnoreCase()", "CS1061"])]
    [Arguments(values: [".AllowExtensions()", "CS1061"])]
    [Arguments(values: [".Write(property: static x => x.Message)", "CS1061"])]
    [Arguments(values: [".OnUnknown(handler: static _ => null!)", "CS1061"])]
    [Arguments(values: [".On<string>(value: \"other\")", "CS0311"])]
    public async Task Extension_ShouldRestrictOperationsToVariants(string operation, string expectedId)
    {
        string source = $$"""
            sealed partial class ExtraErrors : JsonContractExtension<ModuleError>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.FromAttribute<ErrorCodeAttribute>(){{operation}};
            }
            """;

        await Assert.That(value: Compile(source: source).Select(selector: static error => error.Id))
            .Contains(expected: expectedId);
    }

    /// <summary>Регистрации по коду и по атрибуту можно комбинировать.</summary>
    [Test]
    public async Task Extension_ShouldAllowChainingVariants()
        => await AssertCompilesAsync(source: """
            sealed record FirstError : ModuleError;
            sealed record SecondError : ModuleError;
            [ErrorCode(code: "third")]
            sealed record ThirdError : ModuleError;

            sealed partial class ExtraErrors : JsonContractExtension<ModuleError>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.On<FirstError>(value: "first")
                        .FromAttribute<ErrorCodeAttribute>()
                        .On<SecondError>(value: "second");
            }
            """);

    /// <summary>Контракты результатов принимают существующие статические фабрики ModuleActionResult.</summary>
    [Test]
    public async Task Results_ShouldAcceptExistingFactories()
    {
        await AssertCompilesAsync(source: """
            sealed class SuccessContract : JsonContract<ModuleActionSuccessResult>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder
                        .Required(property: static result => result.Screen)
                        .Optional(property: static result => result.Message)
                        .Create(factory: static f => ModuleActionResult.Success(
                            screen: f.Get<DockCore.Sdk.Sdui.Models.SduiScreen>(
                                name: nameof(ModuleActionSuccessResult.Screen)),
                            message: f.Get<string?>(name: nameof(ModuleActionSuccessResult.Message))));
            }

            sealed class FailureContract : JsonContract<ModuleActionFailedResult>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder
                        .Flatten(property: static result => result.Error)
                        .Create(factory: static f => ModuleActionResult.Failure(
                            error: f.Get<ModuleError>(name: nameof(ModuleActionFailedResult.Error))));
            }
            """);
    }

    /// <summary>Flatten с дискриминатором типизирует варианты и обработчик неизвестного значения.</summary>
    [Test]
    public async Task Flatten_ShouldTypeVariantsAndUnknownHandler()
    {
        await AssertCompilesAsync(source: """
            sealed record Response(ModuleActionResult Result);

            sealed class ResponseContract : JsonContract<Response>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder
                        .Flatten(
                            property: static response => response.Result,
                            discriminator: AgentResponseTypes.PropertyName,
                            variants: static variants => variants
                                .On<ModuleActionSuccessResult>(value: AgentResponseTypes.Success)
                                .On<ModuleActionFailedResult>(value: AgentResponseTypes.Error)
                                .OnUnknown(handler: static context =>
                                    throw new InvalidOperationException(message: context.Value))
                        )
                        .Create(factory: static f => new Response(
                            Result: f.Get<ModuleActionResult>(name: nameof(Response.Result))));
            }
            """);
    }

    /// <summary>Контракт с дискриминатором компилируется без обработчика неизвестного варианта.</summary>
    [Test]
    public async Task Discriminator_ShouldAllowKnownVariantsWithoutFallback()
    {
        await AssertCompilesAsync(source: """
            sealed class ErrorContract : JsonContract<ModuleError>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder
                        .Discriminator(property: static error => error.Code)
                        .On<InvalidPayloadError>(value: ModuleErrorCodes.InvalidPayload);
            }
            """);
    }

    /// <summary>OnUnknown передаёт контекст дискриминатора перед параметрами прочитанных полей.</summary>
    [Test]
    public async Task OnUnknown_ShouldPassContextBeforeExplicitlyReadFields()
    {
        await AssertCompilesAsync(source: """
            record Error(string Code, string Message);

            sealed class ErrorContract : JsonContract<Error>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder
                        .Discriminator(property: static error => error.Code)
                        .FromAttribute<ErrorCodeAttribute>()
                        .IgnoreCase()
                        .Write(property: static error => error.Message)
                        .OnUnknown(configure: static unknown => unknown
                            .Required(property: static error => error.Message)
                            .Create(factory: CreateUnknown));

                private static Error CreateUnknown(
                    UnknownDiscriminatorContext context,
                    ICreationParameters<Error> fields)
                    => new Error(Code: context.Value, Message: fields.Get<string>(name: nameof(Error.Message)));
            }
            """);
    }

    /// <summary>Optional сохраняет типы свойств подкласса и словарей.</summary>
    [Test]
    public async Task Optional_ShouldPreserveSubtypeFieldAndDictionaryTypes()
    {
        await AssertCompilesAsync(source: """
            abstract record Route(IReadOnlyDictionary<string, string> Query);
            sealed record SubRoute(string SubPath, IReadOnlyDictionary<string, string> Query) : Route(Query: Query);

            sealed class RouteContract : JsonContract<Route>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder
                        .Optional<SubRoute, string>(property: static route => route.SubPath)
                        .Optional(property: static route => route.Query, ignoreEmpty: true)
                        .Create(factory: Parse);

                private static Route Parse(ICreationParameters<Route> fields)
                    => new SubRoute(
                        SubPath: fields.Get<string?>(name: nameof(SubRoute.SubPath)) ?? String.Empty,
                        Query: fields.Get<IReadOnlyDictionary<string, string>?>(name: nameof(Route.Query))
                            ?? new Dictionary<string, string>());
            }
            """);
    }

    /// <summary>Write-only поле не добавляет аргументов в фабрику создания экземпляра.</summary>
    [Test]
    public async Task Write_ShouldNotAddFactoryArguments()
    {
        await AssertCompilesAsync(source: """
            sealed record Item(int? Count)
            {
                public int Total => Count ?? 0;
            }

            sealed class ItemContract : JsonContract<Item>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder
                        .Optional(property: static item => item.Count, name: "size")
                        .Write(property: static item => item.Total)
                        .Create(factory: static f => new Item(
                            Count: f.Get<int?>(name: nameof(Item.Count))));
            }
            """);
    }

    /// <summary>Optional поставляет nullable-аргументы для значимых и ссылочных типов.</summary>
    [Test]
    public async Task Optional_ShouldSupplyNullableArgumentsForValueAndReferenceTypes()
    {
        await AssertCompilesAsync(source: """
            sealed record Item(int Count, string Name);

            sealed class ItemContract : JsonContract<Item>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder
                        .Optional(property: static item => item.Count)
                        .Optional(property: static item => item.Name)
                        .Create(factory: static f => new Item(
                            Count: f.Get<int?>(name: nameof(Item.Count)) ?? 0,
                            Name: f.Get<string?>(name: nameof(Item.Name)) ?? String.Empty));
            }
            """);
    }

    /// <summary>Фабрика поддерживает больше шестнадцати полей без позиционных перегрузок.</summary>
    [Test]
    [Arguments(values: ["", "f.Get<int>(name: nameof(Item.P{0}))"])]
    [Arguments(values: ["<Fields>", "f.P{0}"])]
    public async Task Create_ShouldAllowMoreThanSixteenFields(string type, string accessor)
    {
        int[] indexes = Enumerable.Range(start: 1, count: 17).ToArray();
        string fields = String.Join(separator: "\n", values: indexes
            .Select(selector: index => $".Required(property: static item => item.P{index}, name: \"field{index}\")"));
        string arguments = String.Join(separator: ", ", values: indexes.Reverse()
            .Select(selector: index => $"P{index}: " + String.Format(
                provider: System.Globalization.CultureInfo.InvariantCulture, format: accessor, arg0: index)));
        var assembly = JsonConverterFixture.Compile(assemblyName: "LargeContract", source: $$"""
            #nullable enable
            using DockCore.Sdk.Serialization;
            using System.Text.Json;

            sealed record Item(
                int P1, int P2, int P3, int P4, int P5, int P6, int P7, int P8,
                int P9, int P10, int P11, int P12, int P13, int P14, int P15, int P16, int P17);

            sealed partial class ItemContract : JsonContract<Item>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder
                        {{fields}}
                        .Create{{type}}(factory: static f => new Item({{arguments}}));

                public static string RoundTrip(string input)
                {
                    var options = new JsonSerializerOptions();
                    DockCore.Generated.JsonContractRegistry.Register(options: options);
                    Item? item = JsonSerializer.Deserialize<Item>(json: input, options: options);
                    return JsonSerializer.Serialize(value: item, options: options);
                }
            }
            """);

        var roundTrip = assembly.GetType(name: "ItemContract")!.GetMethod(name: "RoundTrip")!
            .CreateDelegate<Func<string, string>>();
        string input = JsonSerializer.Serialize(value: indexes.ToDictionary(
            keySelector: static i => $"field{i}", elementSelector: static i => i, comparer: StringComparer.Ordinal));
        await Assert.That(value: roundTrip(arg: input)).IsEqualTo(expected: input);
    }

    /// <summary>Некорректные цепочки билдера контракта отклоняются на этапе компиляции.</summary>
    [Test]
    [Arguments(values: new object[] { ".Required(property: static error => error.Reason)", "CS0029" })]
    [Arguments(values: new object[]
    {
        ".Optional(property: static error => error.FieldName).Create(factory: static () => null!)", "CS1593",
    })]
    [Arguments(values: new object[]
    {
        ".Required(property: static error => error.Reason).Create(factory: static (int i) => null!)", "CS0452",
    })]
    [Arguments(values: new object[]
    {
        ".Discriminator(property: static error => error.Code).On<ModuleActionResult>(value: \"x\")", "CS0311",
    })]
    [Arguments(values: new object[]
    {
        ".Discriminator(property: static error => error.Code)" +
        ".OnUnknown(configure: static unknown => unknown.Required(property: static error => error.Message)" +
        ".Create(factory: static (string message) => null!))", "CS1593",
    })]
    public async Task Configure_ShouldRejectInvalidChains(string chain, string expectedId)
    {
        string source = $$"""
            sealed class ErrorContract : JsonContract<InvalidPayloadError>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder{{chain}};
            }
            """;
        string[] errors = Compile(source: source)
            .Where(predicate: item => item.Severity == DiagnosticSeverity.Error)
            .Select(selector: item => item.Id)
            .ToArray();
        await Assert.That(value: errors).Contains(expected: expectedId);
    }

    /// <summary>Ветка OnUnknown запрещает write-операции и ignoreEmpty на этапе компиляции.</summary>
    [Test]
    [Arguments(values: [".Write(property: static x => x.Code)", "CS1061"])]
    [Arguments(values:
    [
        ".Required(property: static x => x.Message).Write(property: static x => x.Code)", "CS1061",
    ])]
    [Arguments(values: [".Optional(property: static x => x.Message, ignoreEmpty: true)", "CS1739"])]
    [Arguments(values:
    [
        ".Flatten(property: static x => x.Nested, discriminator: \"kind\", " +
        "variants: static v => v.On<InvalidPayloadError>(value: \"invalid\").Write(property: static x => x.Message))",
        "CS1061",
    ])]
    public async Task UnknownReader_ShouldExcludeWriteOperations(string chain, string expectedId)
    {
        string source = $$"""
            sealed record Item(string Code, string Message, ModuleError Nested);
            sealed class Contract : JsonContract<Item>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Discriminator(property: static x => x.Code)
                        .OnUnknown(configure: static unknown => unknown{{chain}}
                            .Create(factory: static (context, fields) => null!));
            }
            """;

        string[] errors = Compile(source: source).Select(selector: item => item.Id).ToArray();
        await Assert.That(value: errors).Contains(expected: expectedId);
    }

    /// <summary>Ветка OnUnknown поддерживает вложенные варианты и пятнадцать полей.</summary>
    [Test]
    public async Task UnknownReader_ShouldAllowNestedVariantsAndFifteenFields()
    {
        string fields = String.Join(separator: "\n", values: Enumerable.Range(start: 1, count: 14)
            .Select(selector: index => $".Required(property: static item => item.P{index})"));
        string arguments = String.Join(separator: ", ", values: Enumerable.Range(start: 1, count: 14)
            .Select(selector: index => $"P{index}: fields.Get<int>(name: nameof(Item.P{index}))"));

        await AssertCompilesAsync(source: $$"""
            sealed record Item(string Code, ModuleError Nested,
                int P1, int P2, int P3, int P4, int P5, int P6, int P7,
                int P8, int P9, int P10, int P11, int P12, int P13, int P14);
            sealed class Contract : JsonContract<Item>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Discriminator(property: static item => item.Code)
                        .OnUnknown(configure: static unknown => unknown
                            .Flatten(
                                property: static item => item.Nested,
                                discriminator: "kind",
                                variants: static v => v.On<InvalidPayloadError>(value: "invalid").IgnoreCase())
                            {{fields}}
                            .Create(factory: static (context, fields) => new Item(
                                Code: context.Value,
                                Nested: fields.Get<ModuleError>(name: nameof(Item.Nested)),
                                {{arguments}})));
            }
            """);
    }

    private static async Task AssertCompilesAsync(string source)
    {
        Diagnostic[] diagnostics = Compile(source: source);
        string details = String.Join(
            separator: Environment.NewLine,
            values: diagnostics.Select(selector: diagnostic => diagnostic.ToString())
        );
        await Assert.That(value: diagnostics).IsEmpty().Because(message: details);
    }

    private static Diagnostic[] Compile(string source)
    {
        const string Imports = """
            #nullable enable
            using System;
            using System.Collections.Generic;
            using DockCore.Sdk.Errors;
            using DockCore.Sdk.Modules.Errors;
            using DockCore.Sdk.Modules.Results;
            using DockCore.Sdk.Creation;
            using DockCore.Sdk.Serialization;
            using DockCore.Shared.Transport;
            """;
        return ExternalCompilation.GetDiagnostics(source: Imports + "\n" + source)
            .Where(predicate: item => item.Severity is DiagnosticSeverity.Error or DiagnosticSeverity.Warning)
            .ToArray();
    }
}
