using DockCore.Json.Generator;
using DockCore.Json.Generator.Analysis;
using DockCore.Json.Generator.Models;
using DockCore.Tests.Infrastructure;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;

namespace DockCore.Tests.Sdk.Serialization;

/// <summary>Проверяет расширения через Roslyn, включая метаданные другой сборки.</summary>
public sealed class JsonContractExtensionTests
{
    private const string Imports = """
        #nullable enable
        using DockCore.Sdk.Errors;
        using DockCore.Sdk.Modules.Errors;
        using DockCore.Sdk.Serialization;
        """;

    private const string LocalError = """
        [ErrorCode(code: "local")]
        sealed record LocalError : ModuleError;

        sealed partial class LocalContract : JsonContract<LocalError>
        {
            protected override JsonDefinition Configure(JsonBuilder builder)
                => builder.Create(factory: static () => new LocalError());
        }
        """;

    /// <summary>Атрибуты расширения читаются только в его сборке.</summary>
    [Test]
    public async Task FromAttribute_ShouldOnlyAddLocalVariantsWithoutAnotherRootConverter()
    {
        GeneratorRunResult run = Run(source: LocalError + """

            sealed record ExplicitError : ModuleError;
            sealed partial class ExplicitContract : JsonContract<ExplicitError>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Create(factory: static () => new ExplicitError());
            }

            sealed partial class ExtraErrors : JsonContractExtension<ModuleError>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.FromAttribute<ErrorCodeAttribute>().On<ExplicitError>(value: "explicit");
            }
            """);

        await Assert.That(value: run.Diagnostics).IsEmpty();
        JsonExtensionModel extension = run.TrackedSteps[nameof(JsonContractAnalysis)]
            .SelectMany(selector: static step => step.Outputs)
            .Select(selector: static item => (item.Value as JsonContractAnalysis)?.Model?.Definition)
            .OfType<JsonExtensionModel>().Single();
        await Assert.That(value: extension.Cases.Select(selector: static item => item.Value))
            .IsEquivalentTo(expected: ["local", "explicit"]);
        string registry = run.GeneratedSources.Single(predicate: static file =>
            file.HintName is "JsonContractRegistry.g.cs").SourceText.ToString();
        await Assert.That(value: registry).DoesNotContain(expected: "ExtraErrors");
        await Assert.That(value: registry).Contains(expected: "LocalContract.Converter");
    }

    /// <summary>Проверяет конфликты с SDK и внутри одной цепочки расширения.</summary>
    [Test]
    [Arguments(values: [""".On<LocalError>(value: "INVALID_PAYLOAD")""", "DCJSON004"])]
    [Arguments(values: [""".On<InvalidPayloadError>(value: "other")""", "DCJSON004"])]
    [Arguments(values: [""".FromAttribute<ErrorCodeAttribute>().On<LocalError>(value: "other")""", "DCJSON004"])]
    [Arguments(values: [""".On<LocalError>(value: "  ")""", "DCJSON004"])]
    [Arguments(values: [""".On<LocalError>(value: System.String.Empty)""", "DCJSON002"])]
    [Arguments(values: [""".On<MissingContractError>(value: "other")""", "DCJSON011"])]
    public async Task Extension_ShouldRejectInvalidVariants(string chain, string expected)
    {
        GeneratorRunResult run = Run(source: LocalError + $$"""

            sealed record MissingContractError : ModuleError;
            sealed partial class ExtraErrors : JsonContractExtension<ModuleError>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder{{chain}};
            }
            """);

        await Assert.That(value: run.Diagnostics.Single().Id).IsEqualTo(expected: expected);
    }

    /// <summary>Два отдельных расширения учитывают правила сравнения исходного контракта.</summary>
    [Test]
    [Arguments(values: ["LOCAL", true])]
    [Arguments(values: ["another", false])]
    public async Task SeparateExtensions_ShouldUseParentComparison(string code, bool duplicate)
    {
        GeneratorRunResult run = Run(source: LocalError + $$"""

            sealed record AnotherError : ModuleError;
            sealed partial class AnotherContract : JsonContract<AnotherError>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Create(factory: static () => new AnotherError());
            }

            sealed partial class First : JsonContractExtension<ModuleError>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.FromAttribute<ErrorCodeAttribute>();
            }

            sealed partial class Second : JsonContractExtension<ModuleError>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.On<AnotherError>(value: "{{code}}");
            }
            """);

        if (duplicate)
            await Assert.That(value: run.Diagnostics.Single().Id).IsEqualTo(expected: "DCJSON004");
        else
            await Assert.That(value: run.Diagnostics).IsEmpty();
    }

    /// <summary>Внешний ключ обёртки и повторное открытие контракта недопустимы.</summary>
    [Test]
    [Arguments(values: ".Discriminator(property: static x => x.Code).AllowExtensions().AllowExtensions()")]
    [Arguments(values:
        ".Flatten(property: static x => x.Error, discriminator: \"kind\", " +
        "variants: static v => v.AllowExtensions()).Create(factory: static x => " +
        "new Reply(Error: x.Get<ModuleError>(name: nameof(Reply.Error))))")]
    public async Task AllowExtensions_ShouldRequireOneModelDiscriminator(string chain)
    {
        GeneratorRunResult run = Run(source: $$"""
            sealed record Reply(ModuleError Error)
            {
                public string Code => Error.Code;
            }

            sealed class ReplyContract : JsonContract<Reply>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder{{chain}};
            }
            """);
        await Assert.That(value: run.Diagnostics.Single().Id).IsEqualTo(expected: "DCJSON012");
    }

    /// <summary>Проверяет закрытые и открытые контракты в исходниках и в сборке ссылок.</summary>
    [Test]
    [Arguments(values: [false, false])]
    [Arguments(values: [false, true])]
    [Arguments(values: [true, false])]
    [Arguments(values: [true, true])]
    public async Task Parent_ShouldControlVisibilityAndCaseSensitivity(bool reference, bool open)
    {
        string option = String.Empty;
        if (open)
            option = ".AllowExtensions()";

        string parent = $$"""
            public abstract record Item(string Kind);
            public sealed record First() : Item(Kind: "item");
            sealed partial class Parent : JsonContract<Item>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Discriminator(property: static item => item.Kind)
                        .On<First>(value: "item"){{option}};
            }
            """;
        const string Extension = """
            sealed record Second() : Item(Kind: "ITEM");
            sealed partial class SecondContract : JsonContract<Second>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Create(factory: static () => new Second());
            }
            sealed partial class ExtraItems : JsonContractExtension<Item>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.On<Second>(value: "ITEM");
            }
            """;
        GeneratorRunResult run;
        if (reference)
            run = Run(source: Extension, references: [CompileReference(source: parent)]);
        else
            run = Run(source: parent + "\n" + Extension);

        if (open)
            await Assert.That(value: run.Diagnostics).IsEmpty();
        else
            await Assert.That(value: run.Diagnostics.Single().Id).IsEqualTo(expected: "DCJSON010");
    }

    /// <summary>Локальные расширения резервируют коды для последующих сборок.</summary>
    [Test]
    public async Task LocalExtension_ShouldPublishItsKeysToConsumers()
    {
        const string Parent = """
            public abstract record Item(string Kind);
            sealed record First() : Item(Kind: "item");
            sealed partial class ItemContract : JsonContract<Item>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Discriminator(property: static x => x.Kind).AllowExtensions().IgnoreCase();
            }
            sealed partial class FirstContract : JsonContract<First>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Create(factory: static () => new First());
            }
            sealed partial class LocalExtension : JsonContractExtension<Item>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.On<First>(value: "item");
            }
            """;
        const string Consumer = """
            sealed record Second() : Item(Kind: "ITEM");
            sealed partial class SecondContract : JsonContract<Second>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Create(factory: static () => new Second());
            }
            sealed partial class AnotherExtension : JsonContractExtension<Item>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.On<Second>(value: "ITEM");
            }
            """;

        GeneratorRunResult run = Run(source: Consumer, references: [CompileReference(source: Parent)]);
        await Assert.That(value: run.Diagnostics.Single().Id).IsEqualTo(expected: "DCJSON004");
    }

    /// <summary>Вариант должен наследовать поля только одного дискриминатора.</summary>
    [Test]
    [Arguments(values: true)]
    [Arguments(values: false)]
    public async Task VariantWithAnotherParent_ShouldReportAmbiguity(bool useExtension)
    {
        string mapping = ".On<Child>(value: \"test\")";
        string extra = String.Empty;
        if (useExtension)
        {
            mapping = ".AllowExtensions()";
            extra = """
                sealed partial class LocalExtension : JsonContractExtension<ILocal>
                {
                    protected override JsonDefinition Configure(JsonBuilder builder)
                        => builder.On<Child>(value: "test");
                }
                """;
        }

        GeneratorRunResult run = Run(source: $$"""
            interface ILocal { string Code { get; } }
            sealed record Child : ModuleError, ILocal;
            sealed partial class ChildContract : JsonContract<Child>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Create(factory: static () => new Child());
            }
            sealed partial class LocalContract : JsonContract<ILocal>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Discriminator(property: static x => x.Code){{mapping}};
            }
            {{extra}}
            sealed partial class ExtraErrors : JsonContractExtension<ModuleError>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.On<Child>(value: "test");
            }
            """);

        await Assert.That(value: run.Diagnostics.Single().Id).IsEqualTo(expected: "DCJSON009");
    }

    /// <summary>Порядок ссылок не должен определять, какой из двух контрактов расширяется.</summary>
    [Test]
    public async Task MultipleOpenContracts_ShouldReportBothAssemblies()
    {
        const string Parent = """
            sealed partial class Parent : JsonContract<InvalidPayloadError>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Discriminator(property: static error => error.Reason).AllowExtensions();
            }
            """;
        const string Extension = """
            sealed record Child : InvalidPayloadError;
            sealed partial class ChildContract : JsonContract<Child>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.Create(factory: static () => new Child { Reason = "test" });
            }
            sealed partial class ExtraErrors : JsonContractExtension<InvalidPayloadError>
            {
                protected override JsonDefinition Configure(JsonBuilder builder)
                    => builder.On<Child>(value: "test");
            }
            """;
        GeneratorRunResult run = Run(source: Extension, references:
        [
            CompileReference(source: Parent, assemblyName: "ContractsA"),
            CompileReference(source: Parent, assemblyName: "ContractsB"),
        ]);
        Diagnostic problem = run.Diagnostics.Single();
        await Assert.That(value: problem.Id).IsEqualTo(expected: "DCJSON007");
        string message = problem.GetMessage(formatProvider: System.Globalization.CultureInfo.InvariantCulture);
        await Assert.That(value: message).Contains(expected: "ContractsA");
        await Assert.That(value: message).Contains(expected: "ContractsB");
    }

    private static PortableExecutableReference CompileReference(string source, string assemblyName = "ParentContracts")
    {
        CSharpCompilation input = ExternalCompilation.Create(source: Imports + "\n" + source)
            .WithAssemblyName(assemblyName: assemblyName);
        CreateDriver().RunGeneratorsAndUpdateCompilation(
            compilation: input, outputCompilation: out Compilation output, diagnostics: out var diagnostics
        );
        using MemoryStream stream = new MemoryStream();
        EmitResult result = output.Emit(
            peStream: stream, options: new EmitOptions(metadataOnly: true, includePrivateMembers: false)
        );
        if (!result.Success || !diagnostics.IsEmpty)
            throw new InvalidOperationException(message: String.Join(
                separator: "\n", values: diagnostics.Concat(second: result.Diagnostics)));

        return MetadataReference.CreateFromImage(peImage: stream.ToArray());
    }

    private static GeneratorRunResult Run(string source, params MetadataReference[] references)
    {
        CSharpCompilation input = ExternalCompilation.Create(source: Imports + "\n" + source);
        input = input.AddReferences(references: references);

        GeneratorDriver driver = CreateDriver().RunGeneratorsAndUpdateCompilation(
            compilation: input, outputCompilation: out Compilation output, diagnostics: out _
        );
        Diagnostic[] errors = output.GetDiagnostics()
            .Where(predicate: static diagnostic => diagnostic.Severity is DiagnosticSeverity.Error).ToArray();
        if (errors.Length != 0)
            throw new InvalidOperationException(message: String.Join<Diagnostic>(separator: "\n", values: errors));

        return driver.GetRunResult().Results.Single();
    }

    private static CSharpGeneratorDriver CreateDriver()
        => CSharpGeneratorDriver.Create(
            generators: [new JsonContractGenerator().AsSourceGenerator()],
            driverOptions: new GeneratorDriverOptions(
                disabledOutputs: IncrementalGeneratorOutputKind.None,
                trackIncrementalGeneratorSteps: true));
}
