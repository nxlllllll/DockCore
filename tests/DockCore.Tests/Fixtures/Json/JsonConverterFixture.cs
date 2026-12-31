using System.Reflection;
using System.Text.Json;
using DockCore.Json.Generator;
using DockCore.Sdk.Serialization;
using DockCore.Tests.Infrastructure;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;

namespace DockCore.Tests.Fixtures.Json;

/// <summary>Компилирует реальные конвертеры в сборке потребителя SDK один раз для всех сценариев.</summary>
internal static class JsonConverterFixture
{
    private const string Source = """
        #nullable enable
        using System;
        using System.Collections.Generic;
        using DockCore.Sdk.Creation;
        using DockCore.Sdk.Errors;
        using DockCore.Sdk.Modules.Errors;
        using DockCore.Sdk.Modules.Results;
        using DockCore.Sdk.Results;
        using DockCore.Sdk.Serialization;
        using DockCore.Shared.Transport;
        using DockCore.Tests.Fixtures.Json;

        namespace Consumer;

        public static class Configuration
        {
            public static void Register(System.Text.Json.JsonSerializerOptions options)
                => DockCore.Generated.JsonContractRegistry.Register(options: options);
        }

        sealed partial class SuccessContract : JsonContract<ModuleActionSuccessResult>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Required(property: static x => x.Screen)
                    .Optional(property: static x => x.Message)
                    .Create(factory: static f => ModuleActionResult.Success(
                        screen: f.Get<DockCore.Sdk.Sdui.Models.SduiScreen>(
                            name: nameof(ModuleActionSuccessResult.Screen)),
                        message: f.Get<string?>(name: nameof(ModuleActionSuccessResult.Message))));
        }

        sealed partial class FailedContract : JsonContract<ModuleActionFailedResult>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Flatten(property: static x => x.Error, onlyWhenNested: true)
                    .Create(factory: static f => ModuleActionResult.Failure(
                        error: f.Get<ModuleError>(name: nameof(ModuleActionFailedResult.Error))));
        }

        sealed partial class ResponseContract : JsonContract<JsonResponse>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Flatten(
                        property: static x => x.Result,
                        discriminator: AgentResponseTypes.PropertyName,
                        variants: static v => v
                            .On<ModuleActionSuccessResult>(value: AgentResponseTypes.Success)
                            .On<ModuleActionFailedResult>(value: AgentResponseTypes.Error)
                            .OnUnknown(handler: Reject))
                    .Create(factory: static f => new JsonResponse(
                        Result: f.Get<ModuleActionResult>(name: nameof(JsonResponse.Result))));

            private static ModuleActionResult Reject(UnknownDiscriminatorContext context)
                => throw new NotSupportedException(message:
                    $"{context.TargetType.Name}/{context.PropertyName}/{context.Value}/{context.BytePosition}");
        }

        sealed partial class ErrorContract : JsonContract<ModuleError>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Discriminator(property: static x => x.Code)
                    .On<ExecutionFailedError>(value: ModuleErrorCodes.ExecutionFailed)
                    .On<InvalidPayloadError>(value: ModuleErrorCodes.InvalidPayload)
                    .IgnoreCase()
                    .Write(property: static x => x.Message);
        }

        sealed partial class ExecutionContract : JsonContract<ExecutionFailedError>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Required(property: static x => x.Operation)
                    .Required(property: static x => x.Reason)
                    .Create(mode: Creation.Initializer);
        }

        public union LookupResult(ModuleError, Lookup) : IResult;
        public union ExplicitResult(ModuleError, Lookup) : IResult;
        public union AmbiguousResult(Lookup, ModuleActionSuccessResult, ModuleError) : IResult;
        public union PlainUnion(ModuleError, Lookup);
        public union UnmappedResult(ModuleError, NoContract) : IResult;
        public sealed record NoContract : ISuccessResult;

        public sealed record Lookup : ISuccessResult
        {
            public required int Code { get; init; }
            public required string[] Values { get; init; }
        }

        sealed partial class ExplicitResultContract : JsonContract<ExplicitResult>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Create(factory: static () => new Lookup { Code = 0, Values = [] });
        }

        sealed partial class LookupContract : JsonContract<Lookup>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Required(property: static value => value.Code)
                    .Required(property: static value => value.Values)
                    .Create(mode: Creation.Initializer);
        }

        public sealed record Initialized
        {
            public required int Number { get; init; }
            public string? Note { get; init; }
            public int Total => Number + 1;
        }

        sealed partial class InitializedContract : JsonContract<Initialized>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Required(property: static x => x.Number)
                    .Optional(property: static x => x.Note)
                    .Write(property: static x => x.Total)
                    .Create(mode: Creation.Initializer);
        }

        public record Keyed(int Id);
        public sealed record RequiredKey(int Id, int Value) : Keyed(Id: Id);
        public sealed record OptionalKey(int Id, int? Value) : Keyed(Id: Id);

        sealed class KeyFields : JsonFragment<Keyed>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Required(property: static x => x.Id).Build();
        }

        sealed partial class RequiredKeyContract : JsonContract<RequiredKey>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Include<KeyFields>()
                    .Required(property: static x => x.Value, name: "id")
                    .Create<Fields>(factory: static f => new RequiredKey(Id: f.Id, Value: f.Value));
        }

        sealed partial class OptionalKeyContract : JsonContract<OptionalKey>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Include<KeyFields>()
                    .Optional(property: static x => x.Value, name: "id")
                    .Create<Fields>(factory: static f => new OptionalKey(Id: f.Id, Value: f.Value));
        }

        public sealed record Self(int Number) : ISelfCreator<Self>
        {
            static Self ISelfCreator<Self>.Create(ICreationParameters<Self> parameters)
                => new Self(Number: parameters.Get<int>(name: nameof(Number)) + 1);
        }

        sealed partial class SelfContract : JsonContract<Self>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Required(property: static x => x.Number, name: "value")
                    .Create(mode: Creation.SelfFactory);
        }

        public sealed record Named(string Text, int? Size);

        sealed partial class NamedContract : JsonContract<Named>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Optional(property: static x => x.Size)
                    .Required(property: static x => x.Text, name: "label")
                    .Create(factory: static fields => new Named(
                        Text: fields.Get<string>(name: nameof(Named.Text)),
                        Size: fields.Get<int?>(name: nameof(Named.Size))));
        }

        public sealed record Typed(string Text, int? Size);

        sealed partial class TypedContract : JsonContract<Typed>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Optional(property: static x => x.Size)
                    .Required(property: static x => x.Text, name: "label")
                    .Create<Fields>(factory: Make);

            private static Typed Make(Fields fields)
                => new Typed(Text: fields.Text, Size: fields.Size);
        }

        public sealed record Nested
        {
            public required Typed Main { get; init; }
            public Typed? Extra { get; init; }
            public Typed[]? Items { get; init; }
        }

        sealed partial class NestedContract : JsonContract<Nested>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Required(property: static x => x.Main)
                    .Optional(property: static x => x.Extra)
                    .Optional(property: static x => x.Items, ignoreEmpty: true)
                    .Create(mode: Creation.Initializer);
        }

        public interface IStamp { string? Note { get; } }

        public record Row
        {
            public required int Id { get; init; }
            public int Total => Id + 1;
        }

        public record Entry : Row, IStamp
        {
            public string? Note { get; init; }
        }

        public sealed record Extended : Entry
        {
            public required int Value { get; init; }
        }

        sealed class RowContract : JsonContract<Row>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Required(property: static x => x.Id, name: "key")
                    .Write(property: static x => x.Total)
                    .Create(factory: static fields => throw new InvalidOperationException());
        }

        sealed partial class NoteFields : JsonFragment<IStamp>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Optional(property: static x => x.Note).Build();
        }

        public sealed record ExplicitStamp(string? Text) : IStamp
        {
            string? IStamp.Note => Text;
        }

        sealed partial class StampContract : JsonContract<ExplicitStamp>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Include<NoteFields>()
                    .Create(factory: static f => new ExplicitStamp(Text: f.Get<string?>(name: nameof(IStamp.Note))));
        }

        sealed class EntryFields : JsonFragment<Entry>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Include<NoteFields>().Build();
        }

        sealed partial class EntryContract : JsonContract<Entry>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Inherit<RowContract>().Include<EntryFields>().Create(mode: Creation.Initializer);
        }

        sealed partial class ExtendedContract : JsonContract<Extended>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Inherit<EntryContract>()
                    .Required(property: static x => x.Value)
                    .Create<Fields>(factory: static fields => new Extended
                    {
                        Value = fields.Value,
                        Note = fields.Note,
                        Id = fields.Id,
                    });
        }

        public abstract record Result;
        public record Basic(string Message) : Result;
        public record Detailed(string Message, int Count) : Basic(Message: Message);
        public sealed record Local(string Secret) : Detailed(Message: "local", Count: 3);
        public sealed record BasicFirst(Result Item);
        public sealed record DetailedFirst(Result Item);

        sealed partial class BasicContract : JsonContract<Basic>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Required(property: static x => x.Message)
                    .Create(factory: static f => new Basic(
                        Message: f.Get<string>(name: nameof(Basic.Message))));
        }

        sealed partial class DetailedContract : JsonContract<Detailed>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Inherit<BasicContract>()
                    .Required(property: static x => x.Count)
                    .Create(factory: static f => new Detailed(
                        Message: f.Get<string>(name: nameof(Detailed.Message)),
                        Count: f.Get<int>(name: nameof(Detailed.Count))));
        }

        sealed partial class BasicFirstContract : JsonContract<BasicFirst>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Flatten(
                        property: static x => x.Item,
                        discriminator: "type",
                        variants: static v => v
                            .On<Basic>(value: "basic")
                            .On<Detailed>(value: "detailed")
                            .OnUnknown(handler: static _ => new Local(Secret: "private")))
                    .Create(factory: static f => new BasicFirst(
                        Item: f.Get<Result>(name: nameof(BasicFirst.Item))));
        }

        sealed partial class DetailedFirstContract : JsonContract<DetailedFirst>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Flatten(
                        property: static x => x.Item,
                        discriminator: "type",
                        variants: static v => v
                            .On<Detailed>(value: "detailed")
                            .On<Basic>(value: "basic"))
                    .Create(factory: static f => new DetailedFirst(
                        Item: f.Get<Result>(name: nameof(DetailedFirst.Item))));
        }

        public record Issue(string Code, string Message);

        [ErrorCode(code: "known")]
        public sealed record Known(int Number) : Issue(Code: "known", Message: "computed");

        sealed partial class IssueContract : JsonContract<Issue>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Discriminator(property: static x => x.Code)
                    .FromAttribute<ErrorCodeAttribute>()
                    .IgnoreCase()
                    .Write(property: static x => x.Message)
                    .OnUnknown(configure: static unknown => unknown
                        .Required(property: static x => x.Message)
                        .Create<UnknownFields>(factory: static (context, fields) =>
                            new Issue(Code: context.Value, Message: fields.Message)));
        }

        sealed partial class KnownContract : JsonContract<Known>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Required(property: static x => x.Number)
                    .Create(factory: static f => new Known(
                        Number: f.Get<int>(name: nameof(Known.Number))));
        }

        public record Root(string Kind);
        public record Middle(string Tag) : Root(Kind: "middle");
        public sealed record Leaf(int Number) : Middle(Tag: "leaf");
        public sealed record Unlisted(int Number) : Root(Kind: "unlisted");
        public sealed record Container(Leaf Item);

        sealed partial class RootContract : JsonContract<Root>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Discriminator(property: static x => x.Kind).On<Middle>(value: "middle");
        }

        sealed partial class MiddleContract : JsonContract<Middle>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Discriminator(property: static x => x.Tag).On<Leaf>(value: "leaf");
        }

        sealed partial class LeafContract : JsonContract<Leaf>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Required(property: static x => x.Number)
                    .Create(factory: static f => new Leaf(
                        Number: f.Get<int>(name: nameof(Leaf.Number))));
        }

        sealed partial class UnlistedContract : JsonContract<Unlisted>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Required(property: static x => x.Number)
                    .Create(factory: static f => new Unlisted(
                        Number: f.Get<int>(name: nameof(Unlisted.Number))));
        }

        sealed partial class ContainerContract : JsonContract<Container>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Flatten(property: static x => x.Item, onlyWhenNested: false)
                    .Create(factory: static f => new Container(
                        Item: f.Get<Leaf>(name: nameof(Container.Item))));
        }

        public sealed record Pair(int Count, Leaf Item);
        public sealed record Envelope(Pair Pair);

        sealed partial class PairContract : JsonContract<Pair>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Required(property: static x => x.Count)
                    .Flatten(property: static x => x.Item, onlyWhenNested: true)
                    .Create<Fields>(factory: static fields => new Pair(Count: fields.Count, Item: fields.Item));
        }

        sealed partial class EnvelopeContract : JsonContract<Envelope>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Flatten(property: static x => x.Pair)
                    .Create(factory: static f => new Envelope(
                        Pair: f.Get<Pair>(name: nameof(Envelope.Pair))));
        }

        public sealed record Batch(IEnumerable<int>? Values);

        sealed partial class BatchContract : JsonContract<Batch>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Optional(property: static x => x.Values, ignoreEmpty: true)
                    .Create(factory: static f => CreateBatch(
                        values: f.Get<IEnumerable<int>?>(name: nameof(Batch.Values))));

            private static Batch CreateBatch(IEnumerable<int>? values)
            {
                bool started = false;
                return new Batch(Values: Once());

                IEnumerable<int> Once()
                {
                    if (started)
                        throw new InvalidOperationException(message: "Second enumeration");

                    started = true;
                    foreach (int value in values ?? [])
                        yield return value;
                }
            }
        }

        public record Page(int Count, Dictionary<string, string>? Query);
        public sealed record SubPage(int Count, Dictionary<string, string>? Query, string Path)
            : Page(Count: Count, Query: Query);

        sealed partial class PageContract : JsonContract<Page>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Optional(property: static x => x.Count)
                    .Optional(property: static x => x.Query, ignoreEmpty: true)
                    .Optional<SubPage, string>(property: static x => x.Path, name: "subPath")
                    .Create(factory: static f => CreatePage(
                        count: f.Get<int?>(name: nameof(Page.Count)),
                        query: f.Get<Dictionary<string, string>?>(name: nameof(Page.Query)),
                        path: f.Get<string?>(name: nameof(SubPage.Path))));

            private static Page CreatePage(int? count, Dictionary<string, string>? query, string? path)
            {
                if (path is null)
                    return new Page(Count: count ?? 0, Query: query);

                return new SubPage(Count: count ?? 0, Query: query, Path: path);
            }
        }
        """;

    private static readonly Lazy<Assembly> Consumer = new Lazy<Assembly>(valueFactory: () => Compile(source: Source));

    internal static JsonSerializerOptions Options()
    {
        JsonSerializerOptions options = new JsonSerializerOptions();
        Action<JsonSerializerOptions> register = Consumer.Value.GetType(name: "Consumer.Configuration")!
            .GetMethod(name: "Register")!.CreateDelegate<Action<JsonSerializerOptions>>();
        register(obj: options);
        DockCoreJsonConfigurator.Configure(options: options);
        return options;
    }

    internal static Type GetModel(string type)
        => Consumer.Value.GetType(name: $"Consumer.{type}", throwOnError: true)!;

    internal static string RoundTrip(string type, string json, JsonSerializerOptions? options = null)
    {
        options ??= Options();
        Type target = GetModel(type: type);
        object? value = JsonSerializer.Deserialize(json: json, returnType: target, options: options);
        return JsonSerializer.Serialize(value: value, inputType: target, options: options);
    }

    internal static Assembly Compile(string source, string assemblyName = "ExternalPlugin")
    {
        CSharpCompilation input = ExternalCompilation.Create(source: source)
            .WithAssemblyName(assemblyName: assemblyName);
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            generators: [new JsonContractGenerator().AsSourceGenerator()]);
        driver.RunGeneratorsAndUpdateCompilation(
            compilation: input, outputCompilation: out Compilation output, diagnostics: out var diagnostics);
        using MemoryStream stream = new MemoryStream();
        EmitResult result = output.Emit(peStream: stream);
        Diagnostic[] problems = diagnostics.Concat(second: result.Diagnostics)
            .Where(predicate: static item => item.Severity is DiagnosticSeverity.Error or DiagnosticSeverity.Warning)
            .ToArray();
        if (!result.Success || problems.Length > 0)
            throw new InvalidOperationException(message: String.Join<Diagnostic>(separator: "\n", values: problems));

        return System.Reflection.Assembly.Load(rawAssembly: stream.ToArray());
    }
}
