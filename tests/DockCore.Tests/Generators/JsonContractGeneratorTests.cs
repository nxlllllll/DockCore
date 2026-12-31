using System.Globalization;
using DockCore.Json.Generator;
using DockCore.Json.Generator.Analysis;
using DockCore.Json.Generator.Models;
using DockCore.Tests.Fixtures.Json;
using DockCore.Tests.Infrastructure;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace DockCore.Tests.Generators;

/// <summary>Проверяет разбор контрактов через Roslyn без исполнения Configure.</summary>
public sealed class JsonContractGeneratorTests
{
    /// <summary>Некорректный способ создания диагностируется на вызове Create.</summary>
    [Test]
    [Arguments(values: ["abstract class Item { public int Id { get; init; } }", "Initializer"])]
    [Arguments(values: ["record Item(int Id);", "Initializer"])]
    [Arguments(values: ["class Item { public int Id { get; private set; } }", "Initializer"])]
    [Arguments(values: ["class Item { public int Id { get; set; } public required int Extra; }", "Initializer"])]
    [Arguments(values: ["class Item { public int Id { get; set; } }", "SelfFactory"])]
    public async Task Create_ShouldRejectInvalidMode(string model, string mode)
    {
        GeneratorRunResult run = Run(source: $$"""
            {{model}}
            sealed partial class Contract : JsonContract<Item>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Required(property: static x => x.Id).Create(mode: Creation.{{mode}});
            }
            """);
        await Assert.That(value: run.Diagnostics.Single().Id).IsEqualTo(expected: "DCJSON013");
    }

    /// <summary>Required и Optional разбираются с индексами аргументов и ссылкой на метод-фабрику.</summary>
    [Test]
    public async Task RequiredAndOptional_ShouldResolveResultFactory()
    {
        JsonObjectModel model = await AnalyzeAsync(source: """
            sealed class SuccessContract : JsonContract<ModuleActionSuccessResult>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder
                        .Required(property: static result => result.Screen)
                        .Optional(property: static result => result.Message)
                        .Create(factory: CreateResult);

                private static ModuleActionSuccessResult CreateResult(
                    ICreationParameters<ModuleActionSuccessResult> f)
                    => ModuleActionResult.Success(
                            screen: f.Get<DockCore.Sdk.Sdui.Models.SduiScreen>(
                                name: nameof(ModuleActionSuccessResult.Screen)),
                            message: f.Get<string?>(name: nameof(ModuleActionSuccessResult.Message)));
            }
            """);

        JsonRequiredFieldModel screen = (JsonRequiredFieldModel)model.Fields[0];
        await Assert.That(value: screen.PropertyName).IsEqualTo(expected: "Screen");
        await Assert.That(value: screen.JsonName).IsNull();
        await Assert.That(value: screen.Argument.Index).IsEqualTo(expected: 0);
        await Assert.That(value: screen.Argument.Type).IsEqualTo(
            expected: "global::DockCore.Sdk.Sdui.Models.SduiScreen");
        JsonOptionalFieldModel message = (JsonOptionalFieldModel)model.Fields[1];
        await Assert.That(value: message.Argument.Index).IsEqualTo(expected: 1);
        await Assert.That(value: message.Argument.Type).IsEqualTo(expected: "string?");
        await Assert.That(value: model.Factory.Method).IsEqualTo(expected:
            "SuccessContract.CreateResult(DockCore.Sdk.Creation.ICreationParameters<" +
            "DockCore.Sdk.Modules.Results.ModuleActionSuccessResult>)");
    }

    /// <summary>Optional сохраняет тип свойства и нумерует аргументы фабрики в обход write-only полей.</summary>
    [Test]
    public async Task Optional_ShouldPreservePropertyTypeAndLiftFactoryArgumentAcrossWrite()
    {
        const string Factory = "static f => new Item(Count: f.Get<int?>(name: nameof(Item.Count)) ?? 0, " +
            "Size: f.Get<int?>(name: nameof(Item.Size)))";
        JsonObjectModel model = await AnalyzeAsync(source: $$"""
            sealed record Item(int Count, int? Size)
            {
                public int Total => Count + (Size ?? 0);
            }

            sealed class ItemContract : JsonContract<Item>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                {
                    return builder
                        .Optional(name: "count", property: static item => { return item.Count; })
                        .Write(property: static item => item.Total)
                        .Optional(property: static item => item.Size)
                        .Create(factory: {{Factory}});
                }
            }
            """);

        JsonOptionalFieldModel count = (JsonOptionalFieldModel)model.Fields[0];
        await Assert.That(value: count.JsonName).IsEqualTo(expected: "count");
        await Assert.That(value: count.PropertyType).IsEqualTo(expected: "int");
        await Assert.That(value: count.Argument.Type).IsEqualTo(expected: "int?");
        await Assert.That(value: count.Argument.Index).IsEqualTo(expected: 0);
        JsonWriteFieldModel total = (JsonWriteFieldModel)model.Fields[1];
        await Assert.That(value: total.PropertyName).IsEqualTo(expected: "Total");
        JsonOptionalFieldModel size = (JsonOptionalFieldModel)model.Fields[2];
        await Assert.That(value: size.PropertyType).IsEqualTo(expected: "int?");
        await Assert.That(value: size.Argument.Index).IsEqualTo(expected: 1);
        await Assert.That(value: size.Argument.Type).IsEqualTo(expected: "int?");
        await Assert.That(value: model.Factory.Method).IsNull();
        await Assert.That(value: model.Factory.Expression).IsEqualTo(expected: Factory);
        await Assert.That(value: model.Factory.DelegateType).IsEqualTo(
            expected: "global::System.Func<global::DockCore.Sdk.Creation.ICreationParameters<global::Item>, " +
                "global::Item>");
    }

    /// <summary>Optional распознаёт перегрузки для свойств подкласса и коллекций с ignoreEmpty.</summary>
    [Test]
    public async Task Optional_ShouldResolveSubtypeAndCollectionOverloads()
    {
        JsonObjectModel model = await AnalyzeAsync(source: """
            abstract record Route(IReadOnlyDictionary<string, string> Query);
            sealed record SubRoute(string Path, IReadOnlyDictionary<string, string> Query) : Route(Query: Query);

            sealed class RouteContract : JsonContract<Route>
            {
                private const bool SkipEmpty = true;

                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder
                        .Optional<SubRoute, string>(property: static route => route.Path)
                        .Optional(
                            ignoreEmpty: SkipEmpty,
                            property: static route => route.Query,
                            name: nameof(Route.Query))
                        .Create(factory: Parse);

                private static Route Parse(ICreationParameters<Route> fields)
                    => throw new NotImplementedException();
            }
            """);

        JsonOptionalFieldModel path = (JsonOptionalFieldModel)model.Fields[0];
        await Assert.That(value: path.DerivedType).IsEqualTo(expected: "global::SubRoute");
        await Assert.That(value: path.IgnoreEmpty).IsFalse();
        JsonOptionalFieldModel query = (JsonOptionalFieldModel)model.Fields[1];
        await Assert.That(value: query.JsonName).IsEqualTo(expected: "Query");
        await Assert.That(value: query.DerivedType).IsNull();
        await Assert.That(value: query.IgnoreEmpty).IsTrue();
        await Assert.That(value: query.Argument.Type).IsEqualTo(
            expected: "global::System.Collections.Generic.IReadOnlyDictionary<string, string>?");
        await Assert.That(value: model.Factory.Expression).IsEqualTo(expected: "Parse");
    }

    /// <summary>Create без полей принимает фабрику без параметров.</summary>
    [Test]
    public async Task Create_ShouldAcceptParameterlessInitializer()
    {
        JsonObjectModel model = await AnalyzeAsync(source: """
            sealed class Item
            {
                public int Count { get; init; }
            }

            sealed class ItemContract : JsonContract<Item>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Create(factory: static () => new Item { Count = 5 });
            }
            """);

        await Assert.That(value: model.Fields).IsEmpty();
        await Assert.That(value: model.Factory.Expression).IsEqualTo(expected: "static () => new Item { Count = 5 }");
        await Assert.That(value: model.Factory.DelegateType).IsEqualTo(expected: "global::System.Func<global::Item>");
    }

    /// <summary>Некорректный селектор свойства или неконстантное имя диагностируются на исходном выражении.</summary>
    [Test]
    [Arguments(values: new object[] { "static x => x.Name?.Trim()", "null", "DCJSON001" })]
    [Arguments(values: new object[] { "static x => x.Other.Name", "null", "DCJSON001" })]
    [Arguments(values: new object[] { "static x => Other.Name", "null", "DCJSON001" })]
    [Arguments(values: new object[] { "static x => x.Name", "Other.Name", "DCJSON002" })]
    public async Task InvalidField_ShouldPointAtOffendingExpression(string selector, string name, string expectedId)
    {
        GeneratorRunResult run = Run(source: $$"""
            sealed record Item(string? Name)
            {
                public Item Other => this;
            }

            sealed class ItemContract : JsonContract<Item>
            {
                private static Item Other => throw new NotSupportedException();

                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder
                        .Optional(property: {{selector}}, name: {{name}})
                        .Create(factory: static f => new Item(
                            Name: f.Get<string?>(name: nameof(Item.Name))));
            }
            """);

        Diagnostic diagnostic = run.Diagnostics.Single();
        await Assert.That(value: diagnostic.Id).IsEqualTo(expected: expectedId);
        await Assert.That(value: diagnostic.Severity).IsEqualTo(expected: DiagnosticSeverity.Error);
        string text = diagnostic.Location.SourceTree!.GetText().ToString(span: diagnostic.Location.SourceSpan);
        string expected = selector;
        if (expectedId is "DCJSON002")
            expected = name;

        await Assert.That(value: text).IsEqualTo(expected: expected);
    }

    /// <summary>Использование чужого JsonBuilder вместо параметра Configure вызывает DCJSON003.</summary>
    [Test]
    public async Task Configure_ShouldRejectForeignBuilder()
    {
        GeneratorRunResult run = Run(source: """
            sealed class ItemContract : JsonContract<int>
            {
                private static JsonBuilder Other => throw new NotSupportedException();

                protected override JsonDefinition Configure(JsonBuilder builder)
                    => Other.Create(factory: static () => 0);
            }
            """);

        await Assert.That(value: run.Diagnostics.Single().Id).IsEqualTo(expected: "DCJSON003");
    }

    /// <summary>Неконстантный аргумент ignoreEmpty в Optional вызывает диагностику DCJSON002.</summary>
    [Test]
    public async Task Optional_ShouldRejectNonConstantIgnoreEmpty()
    {
        GeneratorRunResult run = Run(source: """
            sealed record Item(string[]? Tags);

            sealed class ItemContract : JsonContract<Item>
            {
                private static bool SkipEmpty => true;

                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder
                        .Optional(property: static item => item.Tags, ignoreEmpty: SkipEmpty)
                        .Create(factory: static f => new Item(
                            Tags: f.Get<string[]?>(name: nameof(Item.Tags))));
            }
            """);

        Diagnostic diagnostic = run.Diagnostics.Single();
        await Assert.That(value: diagnostic.Id).IsEqualTo(expected: "DCJSON002");
        string message = diagnostic.GetMessage(formatProvider: CultureInfo.InvariantCulture);
        await Assert.That(value: message).Contains(expected: "ignoreEmpty");
    }

    /// <summary>Анализатор разбирает Flatten и Discriminator и игнорирует посторонние методы Configure.</summary>
    [Test]
    public async Task Configure_ShouldAnalyzeFlattenAndDiscriminatorButIgnoreUnrelatedOverrides()
    {
        GeneratorRunResult run = Run(source: """
            abstract class Base
            {
                public abstract int Configure(int value);
            }

            sealed class Other : Base
            {
                public override int Configure(int value) => value + 1;
            }

            sealed class FailureContract : JsonContract<ModuleActionFailedResult>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder
                        .Flatten(property: static result => result.Error)
                        .Create(factory: static f => ModuleActionResult.Failure(
                            error: f.Get<ModuleError>(name: nameof(ModuleActionFailedResult.Error))));
            }

            sealed class ErrorContract : JsonContract<ModuleError>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder
                        .Discriminator(property: static error => error.Code)
                        .On<InvalidPayloadError>(value: ModuleErrorCodes.InvalidPayload);
            }
            """);

        await Assert.That(value: run.Diagnostics).IsEmpty();
        JsonContractAnalysis[] results = Results(run: run).ToArray();
        await Assert.That(value: results.Length).IsEqualTo(expected: 2);
        JsonContractModel failure = results[0].Model!;
        await Assert.That(value: failure.ContractType).IsEqualTo(expected: "global::FailureContract");
        await Assert.That(value: failure.TargetType).IsEqualTo(
            expected: "global::DockCore.Sdk.Modules.Results.ModuleActionFailedResult");
        JsonFlattenFieldModel flatten = (JsonFlattenFieldModel)((JsonObjectModel)failure.Definition).Fields.Single();
        await Assert.That(value: flatten.PropertyName).IsEqualTo(expected: "Error");
        await Assert.That(value: flatten.Variants).IsNull();
        JsonDiscriminatorModel error = (JsonDiscriminatorModel)results[1].Model!.Definition;
        await Assert.That(value: error.PropertyName).IsEqualTo(expected: "Code");
        await Assert.That(value: error.Variants.Cases.Single().Value).IsEqualTo(expected: "invalid_payload");
        await Assert.That(value: error.Variants.OnUnknown).IsNull();
    }

    /// <summary>FromAttribute собирает только встроенные ошибки SDK и отделяет контекст OnUnknown.</summary>
    [Test]
    public async Task FromAttribute_ShouldOnlyIncludeSdkErrorsAndSeparateFallbackContext()
    {
        GeneratorRunResult run = Run(source: """
            [ErrorCode(code: "plugin")]
            sealed record PluginError : ModuleError;

            sealed class ErrorContract : JsonContract<ModuleError>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder
                        .Discriminator(property: static error => error.Code)
                        .FromAttribute<ErrorCodeAttribute>()
                        .IgnoreCase()
                        .Write(property: static error => error.Message)
                        .OnUnknown(configure: static reader => reader
                            .Required(property: static error => error.Message)
                            .Create(factory: static (context, fields) => throw new Exception(
                                message: fields.Get<string>(name: nameof(ModuleError.Message)))));
            }
            """);

        await Assert.That(value: run.Diagnostics).IsEmpty();
        JsonDiscriminatorModel model = (JsonDiscriminatorModel)Results(run: run).Single().Model!.Definition;
        JsonVariantsModel variants = model.Variants;
        await Assert.That(value: variants.IgnoreCase).IsTrue();
        string[] values = variants.Cases.Select(selector: static item => item.Value)
            .Order(comparer: StringComparer.Ordinal).ToArray();
        await Assert.That(value: String.Join(separator: ",", value: values)).IsEqualTo(
            expected: "confirmation_required,execution_failed,invalid_payload,unknown_command");
        await Assert.That(value: variants.WriteFields.Single().PropertyName).IsEqualTo(expected: "Message");
        JsonRequiredFieldModel message = (JsonRequiredFieldModel)variants.OnUnknown!.Fields.Single();
        await Assert.That(value: message.PropertyName).IsEqualTo(expected: "Message");
        await Assert.That(value: message.Argument.Index).IsEqualTo(expected: 0);
    }

    /// <summary>Flatten разбирает внешний дискриминатор, варианты и обработчик неизвестного значения.</summary>
    [Test]
    public async Task Flatten_ShouldAnalyzeAnExternalDiscriminatorWithAnUnknownHandler()
    {
        JsonObjectModel model = await AnalyzeAsync(source: """
            sealed record Reply(ModuleActionResult Result);

            sealed class ReplyContract : JsonContract<Reply>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder
                        .Flatten(
                            discriminator: AgentResponseTypes.PropertyName,
                            variants: static v => v
                                .On<ModuleActionSuccessResult>(value: AgentResponseTypes.Success)
                                .On<ModuleActionFailedResult>(value: AgentResponseTypes.Error)
                                .OnUnknown(handler: Reject),
                            property: static reply => reply.Result)
                        .Create(factory: static f => new Reply(
                            Result: f.Get<ModuleActionResult>(name: nameof(Reply.Result))));

                private static ModuleActionResult Reject(UnknownDiscriminatorContext context)
                    => throw new Exception(message: context.Value);
            }
            """);

        JsonFlattenFieldModel flatten = (JsonFlattenFieldModel)model.Fields.Single();
        await Assert.That(value: flatten.Argument.Index).IsEqualTo(expected: 0);
        await Assert.That(value: flatten.Discriminator).IsEqualTo(expected: "type");
        JsonVariantsModel variants = flatten.Variants!;
        await Assert.That(value: variants.IgnoreCase).IsFalse();
        await Assert.That(value: variants.Cases[0].Value).IsEqualTo(expected: "success");
        await Assert.That(value: variants.Cases[1].Value).IsEqualTo(expected: "error");
        await Assert.That(value: variants.OnUnknown!.Fields).IsEmpty();
        await Assert.That(value: variants.OnUnknown.Factory.Expression).IsEqualTo(expected: "Reject");
    }

    /// <summary>Дубликаты, пустые значения и неверные типы вариантов сообщаются диагностиками DCJSON002/DCJSON004.</summary>
    [Test]
    [Arguments(values: new object[] { ".On<UnknownCommandError>(value: \"A\").IgnoreCase()", "DCJSON004" })]
    [Arguments(values: new object[] { ".On<InvalidPayloadError>(value: \"b\")", "DCJSON004" })]
    [Arguments(values: new object[] { ".On<UnknownCommandError>(value: \" \")", "DCJSON004" })]
    [Arguments(values: new object[] { ".On<UnknownCommandError>(value: Other)", "DCJSON002" })]
    [Arguments(values: new object[] { ".On<ModuleError>(value: \"base\")", "DCJSON004" })]
    [Arguments(values: new object[] { ".FromAttribute<ErrorCodeAttribute>()", "DCJSON004" })]
    public async Task InvalidVariant_ShouldReportDiagnostic(string expression, string id)
    {
        GeneratorRunResult run = Run(source: $$"""
            sealed class ErrorContract : JsonContract<ModuleError>
            {
                private static string Other => "other";

                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Discriminator(property: static error => error.Code)
                        .On<InvalidPayloadError>(value: "a")
                        {{expression}};
            }
            """);

        await Assert.That(value: run.Diagnostics.Single().Id).IsEqualTo(expected: id);
    }

    /// <summary>Partial-контракт в глобальном пространстве имён генерирует конвертер и реестр.</summary>
    [Test]
    public async Task PartialContract_ShouldGenerateInGlobalNamespace()
    {
        GeneratorRunResult run = Run(source: """
            sealed partial class SimpleContract : JsonContract<int>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Create(factory: static () => 1);
            }
            """);

        await Assert.That(value: run.Diagnostics).IsEmpty();
        string[] names = run.GeneratedSources.Select(selector: static output => output.HintName).ToArray();
        await Assert.That(value: names).IsEquivalentTo(
            expected: ["SimpleContract.Converter.g.cs", "JsonContractRegistry.g.cs"]
        );
    }

    /// <summary>Обобщённый partial-контракт отклоняется диагностикой DCJSON005 без генерации кода.</summary>
    [Test]
    public async Task GenericPartialContract_ShouldReportDeclaration()
    {
        GeneratorRunResult run = Run(source: """
            sealed partial class GenericContract<T> : JsonContract<int>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Create(factory: static () => 1);
            }
            """);

        await Assert.That(value: run.Diagnostics.Single().Id).IsEqualTo(expected: "DCJSON005");
        await Assert.That(value: run.GeneratedSources).IsEmpty();
    }

    /// <summary>Нестатическая фабрика с захватом экземпляра или билдера диагностируется как DCJSON006.</summary>
    [Test]
    [Arguments(values: "Create")]
    [Arguments(values: "() => Create()")]
    [Arguments(values: "() => builder.GetHashCode()")]
    public async Task CapturedFactory_ShouldReportOriginalExpression(string factory)
    {
        GeneratorRunResult run = Run(source: $$"""
            sealed partial class CapturingContract : JsonContract<int>
            {
                private int Create() => GetHashCode();

                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Create(factory: {{factory}});
            }
            """);

        Diagnostic problem = run.Diagnostics.Single();
        await Assert.That(value: problem.Id).IsEqualTo(expected: "DCJSON006");
        string expression = problem.Location.SourceTree!.GetText().ToString(span: problem.Location.SourceSpan);
        await Assert.That(value: expression).IsEqualTo(expected: factory);
        await Assert.That(value: run.GeneratedSources).IsEmpty();
    }

    /// <summary>Два генерируемых контракта для одного типа сообщают DCJSON007 с обоими объявлениями.</summary>
    [Test]
    [Arguments(values: "Payload<string>")]
    [Arguments(values: "Payload<string?>")]
    public async Task DuplicateGeneratedContracts_ShouldPointAtBothDeclarations(string secondType)
    {
        GeneratorRunResult run = Run(source: $$"""
            sealed record Payload<T>();

            sealed partial class FirstContract : JsonContract<Payload<string>>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Create(factory: static () => new Payload<string>());
            }

            sealed partial class SecondContract : JsonContract<{{secondType}}>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Create(factory: static () => new {{secondType}}());
            }
            """);

        Diagnostic problem = run.Diagnostics.Single();
        await Assert.That(value: problem.Id).IsEqualTo(expected: "DCJSON007");
        await Assert.That(value: problem.Severity).IsEqualTo(expected: DiagnosticSeverity.Error);
        string message = problem.GetMessage(formatProvider: CultureInfo.InvariantCulture);
        await Assert.That(value: message).Contains(expected: "Payload");
        await Assert.That(value: message).Contains(expected: "FirstContract");
        await Assert.That(value: message).Contains(expected: "SecondContract");
        await Assert.That(value: GetIdentifier(location: problem.Location)).IsEqualTo(expected: "SecondContract");
        await Assert.That(value: GetIdentifier(location: problem.AdditionalLocations.Single()))
            .IsEqualTo(expected: "FirstContract");

        static string GetIdentifier(Location location)
            => location.SourceTree!.GetText().ToString(span: location.SourceSpan);
    }

    /// <summary>Nullable и non-nullable значимые аргументы типа считаются разными контрактами.</summary>
    [Test]
    public async Task NullableValueTypeArguments_ShouldIdentifyDifferentContracts()
    {
        GeneratorRunResult run = Run(source: """
            sealed record Payload<T>();

            sealed partial class NumberContract : JsonContract<Payload<int>>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Create(factory: static () => new Payload<int>());
            }

            sealed partial class NullableNumberContract : JsonContract<Payload<int?>>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Create(factory: static () => new Payload<int?>());
            }
            """);

        await Assert.That(value: run.Diagnostics).IsEmpty();
        string[] names = run.GeneratedSources.Select(selector: static output => output.HintName).ToArray();
        await Assert.That(value: names).IsEquivalentTo(expected:
        [
            "NumberContract.Converter.g.cs",
            "NullableNumberContract.Converter.g.cs",
            "JsonContractRegistry.g.cs",
        ]);
    }

    /// <summary>Flatten связывает только генерируемые контракты по полностью квалифицированному типу.</summary>
    [Test]
    public async Task Flatten_ShouldLinkOnlyGeneratedContractsByQualifiedType()
    {
        GeneratorRunResult run = Run(source: """
            namespace Local
            {
                sealed record Info(int Count);

                sealed class AnalysisOnly : JsonContract<Info>
                {
                    protected override JsonDefinition Configure(JsonBuilder builder)
                        => builder.Create(factory: static () => new Info(Count: 0));
                }

                sealed partial class StatsContract : JsonContract<Info>
                {
                    protected override JsonDefinition Configure(JsonBuilder builder)
                        => builder.Required(property: static x => x.Count)
                            .Create(factory: static f => new Info(
                                Count: f.Get<int>(name: nameof(Info.Count))));
                }
            }

            namespace Other
            {
                sealed record Info(string Text);
                sealed record Envelope(Local.Info Stats, Info Details);

                sealed partial class EnvelopeContract : JsonContract<Envelope>
                {
                    protected override JsonDefinition Configure(JsonBuilder builder)
                        => builder.Flatten(property: static x => x.Stats)
                            .Flatten(property: static x => x.Details)
                            .Create(factory: static f => new Envelope(
                                Stats: f.Get<Local.Info>(name: nameof(Envelope.Stats)),
                                Details: f.Get<Info>(name: nameof(Envelope.Details))));
                }
            }
            """);

        await Assert.That(value: run.Diagnostics).IsEmpty();
        string registry = run.GeneratedSources.Single(predicate: static output =>
            output.HintName is "JsonContractRegistry.g.cs").SourceText.ToString();
        await Assert.That(value: registry).Contains(expected: "new global::Local.StatsContract.Converter()");
        await Assert.That(value: registry).Contains(expected: "new global::Other.EnvelopeContract.Converter()");
        await Assert.That(value: registry).DoesNotContain(expected: "AnalysisOnly");
        string source = run.GeneratedSources.Single(predicate: static output =>
            output.HintName is "Other.EnvelopeContract.Converter.g.cs").SourceText.ToString();
        await Assert.That(value: source).Contains(expected: "global::Local.StatsContract.Converter.ReadContent(");
        await Assert.That(value: source).Contains(expected: "global::Local.StatsContract.Converter.WriteContent(");
        await Assert.That(value: source).Contains(expected: "ReadNested<global::Other.Info>(");
        await Assert.That(value: source).Contains(expected: "WriteNested<global::Other.Info>(");
    }

    /// <summary>JsonMappedBy требует контракт для аннотированного типа и иначе сообщает DCJSON008.</summary>
    [Test]
    [Arguments(values: "string")]
    [Arguments(values: "OtherContract")]
    public async Task JsonMappedBy_ShouldRequireAContractForTheAnnotatedType(string contract)
    {
        GeneratorRunResult run = Run(source: $"""
            [JsonMappedBy<{contract}>]
            sealed record Payload();
            abstract class OtherContract : JsonContract<object>;
            """);

        Diagnostic problem = run.Diagnostics.Single();
        await Assert.That(value: problem.Id).IsEqualTo(expected: "DCJSON008");
        await Assert.That(value: problem.Severity).IsEqualTo(expected: DiagnosticSeverity.Error);
        await Assert.That(value: problem.GetMessage(formatProvider: CultureInfo.InvariantCulture))
            .Contains(expected: "Payload");
    }

    /// <summary>JsonMappedBy допускает унаследованные контракты без запуска генерации кода.</summary>
    [Test]
    public async Task JsonMappedBy_ShouldAllowIndirectContractsWithoutTriggeringGeneration()
    {
        GeneratorRunResult run = Run(source: """
            [JsonMappedBy<PayloadContract>]
            sealed record Payload();
            abstract class BaseContract<T> : JsonContract<T>;
            abstract class PayloadContract : BaseContract<Payload>;
            """);

        await Assert.That(value: run.Diagnostics).IsEmpty();
        await Assert.That(value: run.GeneratedSources).IsEmpty();
    }

    /// <summary>Неконстантный флаг onlyWhenNested отклоняется диагностикой DCJSON002.</summary>
    [Test]
    public async Task OnlyWhenNested_ShouldRejectRuntimeOptions()
    {
        GeneratorRunResult run = Run(source: """
            sealed partial class FailureContract : JsonContract<ModuleActionFailedResult>
            {
                static bool Enabled => true;
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Flatten(property: static x => x.Error, onlyWhenNested: Enabled)
                        .Create(factory: static f => ModuleActionResult.Failure(
                            error: f.Get<ModuleError>(name: nameof(ModuleActionFailedResult.Error))));
            }
            """);

        await Assert.That(value: run.Diagnostics.Single().Id).IsEqualTo(expected: "DCJSON002");
    }

    /// <summary>Вариант с двумя родительскими контрактами сообщает DCJSON009 с указанием обоих родителей.</summary>
    [Test]
    public async Task VariantWithTwoParentContracts_ShouldReportBothParents()
    {
        GeneratorRunResult run = Run(source: """
            interface IFirst { string Kind { get; } }
            interface ISecond { string Code { get; } }
            sealed record Leaf() : IFirst, ISecond
            {
                public string Kind => "one";
                public string Code => "two";
            }

            sealed partial class FirstContract : JsonContract<IFirst>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Discriminator(property: static x => x.Kind).On<Leaf>(value: "one");
            }

            sealed partial class SecondContract : JsonContract<ISecond>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Discriminator(property: static x => x.Code).On<Leaf>(value: "two");
            }

            sealed partial class LeafContract : JsonContract<Leaf>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Create(factory: static () => new Leaf());
            }
            """);

        Diagnostic problem = run.Diagnostics.Single();
        await Assert.That(value: problem.Id).IsEqualTo(expected: "DCJSON009");
        await Assert.That(value: problem.Severity).IsEqualTo(expected: DiagnosticSeverity.Error);
        string message = problem.GetMessage(formatProvider: CultureInfo.InvariantCulture);
        await Assert.That(value: message).Contains(expected: "FirstContract");
        await Assert.That(value: message).Contains(expected: "SecondContract");
    }

    /// <summary>Фрагмент не образует самостоятельный контракт даже с partial.</summary>
    [Test]
    public async Task Fragment_ShouldNotEmitCode()
    {
        GeneratorRunResult run = Run(source: """
            record Item(int Id);
            sealed partial class Fields : JsonFragment<Item>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Required(property: static x => x.Id).Build();
            }
            """);
        await Assert.That(value: run.Diagnostics).IsEmpty();
        await Assert.That(value: run.GeneratedSources).IsEmpty();
    }

    /// <summary>Проверяет совместимость источника и уникальность имён после разворачивания.</summary>
    [Test]
    [Arguments(values: [".Include<BaseContract>()"])]
    [Arguments(values: [".Inherit<Fields>()"])]
    [Arguments(values: [".Inherit<Contract>()"])]
    [Arguments(values: [".Inherit<OtherContract>()"])]
    [Arguments(values: [".Include<OtherFields>()"])]
    [Arguments(values: [".Include<Fields>().Include<Fields>()"])]
    [Arguments(values: [".Inherit<BaseContract>().Include<Fields>()"])]
    [Arguments(values: [".Include<Fields>().Required(property: static x => x.Id, name: \"other\")"])]
    [Arguments(values: [".Inherit<BaseContract>().Required(property: static x => x.Value, name: \"key\")"])]
    public async Task Compose_ShouldRejectInvalidSources(string chain)
    {
        GeneratorRunResult run = Run(source: $$"""
            record Base(int Id);
            record Item(int Id, int Value) : Base(Id: Id);
            record Other(int Id);

            sealed class BaseContract : JsonContract<Base>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Required(property: static x => x.Id, name: "key").Create(factory: static f => null!);
            }

            sealed class OtherContract : JsonContract<Other>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Create(factory: static () => null!);
            }

            sealed class Fields : JsonFragment<Base>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Required(property: static x => x.Id).Build();
            }

            sealed class OtherFields : JsonFragment<Other>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Required(property: static x => x.Id).Build();
            }

            sealed class Contract : JsonContract<Item>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder{{chain}}.Create(factory: static f => null!);
            }
            """);

        await Assert.That(value: run.Diagnostics.Single().Id).IsEqualTo(expected: "DCJSON014");
    }

    /// <summary>Диагностика циклов работает и без подключившего фрагмент контракта.</summary>
    [Test]
    public async Task Include_ShouldRejectCycles()
    {
        GeneratorRunResult run = Run(source: """
            sealed class First : JsonFragment<string>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Include<Second>().Build();
            }

            sealed class Second : JsonFragment<string>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Include<First>().Build();
            }
            """);

        await Assert.That(value: run.Diagnostics.Length).IsEqualTo(expected: 2);
        foreach (Diagnostic error in run.Diagnostics)
            await Assert.That(value: error.Id).IsEqualTo(expected: "DCJSON014");
    }

    /// <summary>Значение необязательного поля нельзя присвоить свойству без поддержки null.</summary>
    [Test]
    [Arguments(values: "int")]
    [Arguments(values: "string")]
    public async Task Initializer_ShouldRejectNullableAssignment(string type)
    {
        GeneratorRunResult run = Run(source: $$"""
            sealed class Item { public required {{type}} Value { get; init; } }

            sealed partial class Contract : JsonContract<Item>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Optional(property: static x => x.Value).Create(mode: Creation.Initializer);
            }
            """);

        await Assert.That(value: run.Diagnostics.Single().Id).IsEqualTo(expected: "DCJSON013");
    }

    /// <summary>Проверяет Get по именам свойств, включая алиасы JSON и поля только для записи.</summary>
    [Test]
    [Arguments(values: ["int", "nameof(Item.Total)", "DCJSON015", DiagnosticSeverity.Error])]
    [Arguments(values: ["int", "\"size\"", "DCJSON015", DiagnosticSeverity.Error])]
    [Arguments(values: ["int", "nameof(Item.Count)", "DCJSON016", DiagnosticSeverity.Error])]
    [Arguments(values: ["object", "nameof(Item.Text)", "DCJSON016", DiagnosticSeverity.Error])]
    [Arguments(values: ["string", "nameof(Item.Text)", "DCJSON017", DiagnosticSeverity.Warning])]
    [Arguments(values: ["int?", "\"Count\"", "DCJSON018", DiagnosticSeverity.Info])]
    public async Task Get_ShouldCheckLambda(string type, string key, string id, DiagnosticSeverity severity)
    {
        GeneratorRunResult run = Run(source: $$"""
            record Item(int Count, string? Text)
            {
                public int Total => Count;
            }

            sealed partial class Contract : JsonContract<Item>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Optional(property: static x => x.Count, name: "size")
                        .Optional(property: static x => x.Text)
                        .Write(property: static x => x.Total)
                        .Create(factory: static fields =>
                        {
                            _ = fields.Get<{{type}}>(name: {{key}});
                            return new Item(Count: 0, Text: null);
                        });
            }
            """);

        Diagnostic problem = run.Diagnostics.Single();
        await Assert.That(value: problem.Id).IsEqualTo(expected: id);
        await Assert.That(value: problem.Severity).IsEqualTo(expected: severity);
        await Assert.That(value: problem.Location.IsInSource).IsTrue();
    }

    /// <summary>Проверяет фабрику на модели, в том числе явную реализацию интерфейса.</summary>
    [Test]
    [Arguments(values: ["public static Item Create"])]
    [Arguments(values: ["static Item ISelfCreator<Item>.Create"])]
    public async Task Get_ShouldCheckModelFactory(string method)
    {
        GeneratorRunResult run = Run(source: $$"""
            sealed record Item(long Id) : ISelfCreator<Item>
            {
                {{method}}(ICreationParameters<Item> fields)
                    => new Item(Id: fields.Get<int>(name: nameof(Id)));
            }

            sealed partial class Contract : JsonContract<Item>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Required(property: static x => x.Id).Create(mode: Creation.SelfFactory);
            }
            """);
        await Assert.That(value: run.Diagnostics.Single().Id).IsEqualTo(expected: "DCJSON016");
    }

    /// <summary>Учитывает только параметры конкретной фабрики, включая обработчик неизвестного кода.</summary>
    [Test]
    public async Task Get_ShouldCheckFallbackMethod()
    {
        GeneratorRunResult run = Run(source: """
            record Item(string Kind, string Message);
            sealed partial class Contract : JsonContract<Item>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Discriminator(property: static x => x.Kind)
                        .OnUnknown(configure: static reader => reader
                            .Required(property: static x => x.Message)
                            .Create(factory: Parse));

                private static Item Parse(UnknownDiscriminatorContext context, ICreationParameters<Item> fields)
                    => new Item(Kind: context.Value, Message: fields.Get<string>(name: nameof(Item.Kind)));
            }
            """);
        await Assert.That(value: run.Diagnostics.Single().Id).IsEqualTo(expected: "DCJSON015");
    }

    /// <summary>Имя из переменной проверяет сама фабрика во время выполнения.</summary>
    [Test]
    public async Task Get_ShouldAllowDynamicName()
    {
        GeneratorRunResult run = Run(source: """
            record Item(int Id);
            sealed partial class Contract : JsonContract<Item>
            {
                private static string Key => nameof(Item.Id);

                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Required(property: static x => x.Id)
                        .Create(factory: static fields => new Item(Id: fields.Get<int>(name: Key)));
            }
            """);
        await Assert.That(value: run.Diagnostics).IsEmpty();
    }

    /// <summary>Отвергает посторонние типы вместо генерируемого контейнера.</summary>
    [Test]
    [Arguments(values: "string")]
    [Arguments(values: "Fields")]
    [Arguments(values: "Other.Fields")]
    public async Task Create_ShouldRejectForeignFields(string type)
    {
        GeneratorRunResult run = Run(source: $$"""
            class Fields;
            class Other { public sealed class Fields; }
            record Item(int Id);
            sealed partial class Contract : JsonContract<Item>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Required(property: static x => x.Id)
                        .Create<{{type}}>(factory: static fields => new Item(Id: 0));
            }
            """);

        await Assert.That(value: run.Diagnostics.Single().Id).IsEqualTo(expected: "DCJSON019");
    }

    /// <summary>У типизированного набора есть только читаемые свойства и нет поиска по строке.</summary>
    [Test]
    public async Task Create_ShouldExposeOnlyReadableFields()
    {
        const string Source = """
            #nullable enable
            using DockCore.Sdk.Serialization;
            record Item(int Id, string? Text)
            {
                public int Total => Id;
            }

            sealed partial class Contract : JsonContract<Item>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Required(property: static x => x.Id, name: "key")
                        .Optional(property: static x => x.Text)
                        .Write(property: static x => x.Total)
                        .Create<Fields>(factory: static fields => new Item(Id: fields.Id, Text: fields.Text));
            }
            """;

        CSharpCompilation input = ExternalCompilation.Create(source: Source);
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            generators: [new JsonContractGenerator().AsSourceGenerator()]);
        driver.RunGeneratorsAndUpdateCompilation(
            compilation: input, outputCompilation: out var output, diagnostics: out var problems);
        await Assert.That(value: problems).IsEmpty();
        await Assert.That(value: output.GetDiagnostics()
            .Where(predicate: static d => d.Severity >= DiagnosticSeverity.Warning)).IsEmpty();

        var contract = output.GetTypeByMetadataName(fullyQualifiedMetadataName: "Contract")!;
        var fields = contract.GetTypeMembers(name: "Fields").Single();
        var properties = fields.GetMembers().OfType<IPropertySymbol>().ToArray();
        await Assert.That(value: properties.Select(selector: static p => p.Name))
            .IsEquivalentTo(expected: ["Id", "Text"]);
        await Assert.That(value: properties[0].IsRequired).IsTrue();
        await Assert.That(value: properties[1].NullableAnnotation).IsEqualTo(expected: NullableAnnotation.Annotated);
        await Assert.That(value: fields.BaseType!.SpecialType).IsEqualTo(expected: SpecialType.System_Object);
        await Assert.That(value: fields.GetMembers(name: "Get")).IsEmpty();
    }

    /// <summary>Оба вложенных типа доступны при обработке неизвестного варианта внутри Flatten.</summary>
    [Test]
    public async Task Create_ShouldBindNestedUnknownFactory()
    {
        var assembly = JsonConverterFixture.Compile(assemblyName: "NestedFallback", source: """
            #nullable enable
            using DockCore.Sdk.Serialization;
            using System.Text.Json;
            record Item(string Code, int Id);
            sealed record Report(Item Item);
            sealed partial class ReportContract : JsonContract<Report>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Flatten(
                        property: static x => x.Item,
                        discriminator: "kind",
                        variants: static v => v.OnUnknown(configure: static unknown => unknown
                            .Required(property: static x => x.Id)
                            .Create<UnknownFields>(factory: static (context, fields) =>
                                new Item(Code: context.Value, Id: fields.Id))))
                        .Create<Fields>(factory: static fields => new Report(Item: fields.Item));

                public static string Read(string json)
                {
                    var options = new JsonSerializerOptions();
                    DockCore.Generated.JsonContractRegistry.Register(options: options);
                    Item item = JsonSerializer.Deserialize<Report>(json: json, options: options)!.Item;
                    return $"{item.Code}-{item.Id}";
                }
            }
            """);

        var read = assembly.GetType(name: "ReportContract")!.GetMethod(name: "Read")!
            .CreateDelegate<Func<string, string>>();
        string value = read(arg: """{"kind":"custom","Id":42}""");
        await Assert.That(value: value).IsEqualTo(expected: "custom-42");
    }

    private static async Task<JsonObjectModel> AnalyzeAsync(string source)
    {
        GeneratorRunResult run = Run(source: source);
        await Assert.That(value: run.Diagnostics).IsEmpty();
        return (JsonObjectModel)Results(run: run).Single().Model!.Definition;
    }

    private static IEnumerable<JsonContractAnalysis> Results(GeneratorRunResult run)
        => run.TrackedSteps[nameof(JsonContractAnalysis)]
            .SelectMany(selector: step => step.Outputs)
            .Select(selector: output => output.Value)
            .OfType<JsonContractAnalysis>();

    private static GeneratorRunResult Run(string source)
    {
        const string Imports = """
            #nullable enable
            using System;
            using System.Collections.Generic;
            using DockCore.Sdk.Modules.Errors;
            using DockCore.Sdk.Modules.Results;
            using DockCore.Sdk.Creation;
            using DockCore.Sdk.Serialization;
            using DockCore.Sdk.Errors;
            using DockCore.Shared.Transport;
            """;
        CSharpCompilation compilation = ExternalCompilation.Create(source: Imports + "\n" + source);
        Diagnostic[] errors = compilation.GetDiagnostics()
            .Where(predicate: diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .ToArray();
        if (errors.Length != 0)
            throw new InvalidOperationException(message: String.Join<Diagnostic>(separator: "\n", values: errors));

        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            generators: [new JsonContractGenerator().AsSourceGenerator()],
            driverOptions: new GeneratorDriverOptions(
                disabledOutputs: IncrementalGeneratorOutputKind.None,
                trackIncrementalGeneratorSteps: true));
        return driver.RunGenerators(compilation: compilation).GetRunResult().Results.Single();
    }
}
