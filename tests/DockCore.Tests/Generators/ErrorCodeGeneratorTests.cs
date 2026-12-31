using DockCore.Json.Generator;
using DockCore.Tests.Infrastructure;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace DockCore.Tests.Generators;

/// <summary>Проверяет таблицу кодов SDK и конструкторы ошибок других сборок.</summary>
public sealed class ErrorCodeGeneratorTests
{
    /// <summary>Для встроенных ошибок SDK генерируются точные сравнения типов с экранированием кодов.</summary>
    [Test]
    public async Task BuiltInTypes_ShouldGenerateExactTypeComparisonsWithEscapedCodes()
    {
        const string Source = """
            namespace DockCore.Sdk.Errors;

            public sealed partial class ErrorCodeAttribute : System.Attribute
            {
                public ErrorCodeAttribute(string code) { }
                private static partial string? GetBuiltInCode(System.Type type);
            }

            [ErrorCode(code: "a\"b")]
            public record BaseError;
            public record ChildError : BaseError;
            """;
        CSharpCompilation input = CSharpCompilation.Create(
            assemblyName: "Sample",
            syntaxTrees: [CSharpSyntaxTree.ParseText(text: Source)],
            references: [MetadataReference.CreateFromFile(path: typeof(Attribute).Assembly.Location)],
            options: new CSharpCompilationOptions(outputKind: OutputKind.DynamicallyLinkedLibrary)
        );

        GeneratorDriver driver = CreateDriver().RunGeneratorsAndUpdateCompilation(
            compilation: input, outputCompilation: out Compilation output, diagnostics: out var diagnostics
        );
        await Assert.That(value: diagnostics).IsEmpty();
        await Assert.That(value: output.GetDiagnostics()
            .Where(predicate: static item => item.Severity is DiagnosticSeverity.Error)).IsEmpty();
        string generated = driver.GetRunResult().GeneratedTrees.Single().ToString();
        await Assert.That(value: generated).Contains(expected: "type == typeof(global::DockCore.Sdk.Errors.BaseError)");
        await Assert.That(value: generated).Contains(expected: "return \"a\\\"b\";");
        await Assert.That(value: generated).DoesNotContain(expected: "ChildError");
    }

    /// <summary>Во внешней сборке плагина не генерируется повторная таблица кодов SDK.</summary>
    [Test]
    public async Task ExternalPlugin_ShouldNotGenerateAnotherSdkLookup()
    {
        CSharpCompilation input = ExternalCompilation.Create(source: """
            using DockCore.Sdk.Errors;
            using DockCore.Sdk.Modules.Errors;

            [ErrorCode(code: "custom")]
            sealed record PluginError : ModuleError;
            """);
        GeneratorDriver driver = CreateDriver().RunGenerators(compilation: input);
        await Assert.That(value: driver.GetRunResult().Diagnostics).IsEmpty();
        await Assert.That(value: driver.GetRunResult().GeneratedTrees).IsEmpty();
    }

    /// <summary>Внешняя сборка может запросить конструктор, не дублируя таблицу SDK.</summary>
    [Test]
    public async Task SealedError_ShouldReceiveItsDeclaredCodeInTheConstructor()
    {
        CSharpCompilation input = ExternalCompilation.Create(source: """
            using DockCore.Sdk.Errors;
            using DockCore.Sdk.Modules.Errors;
            namespace Sample;

            [ErrorCode(code: "a\"b")]
            public sealed partial record LocalError : ModuleError
            {
                public partial LocalError();
            }
            """);
        GeneratorDriver driver = CreateDriver().RunGeneratorsAndUpdateCompilation(
            compilation: input, outputCompilation: out Compilation output, diagnostics: out var diagnostics);
        await Assert.That(value: diagnostics).IsEmpty();
        await Assert.That(value: output.GetDiagnostics()
            .Where(predicate: static item => item.Severity is DiagnosticSeverity.Error)).IsEmpty();
        string generated = driver.GetRunResult().GeneratedTrees.Single().ToString();
        await Assert.That(value: generated).Contains(expected: """base(code: "a\"b")""");
    }

    /// <summary>Генератор не фиксирует код наследуемого типа и не заменяет авторский конструктор.</summary>
    [Test]
    public async Task OpenOrImplementedConstructors_ShouldNotReceiveGeneratedCode()
    {
        CSharpCompilation input = ExternalCompilation.Create(source: """
            using DockCore.Sdk.Errors;
            using DockCore.Sdk.Modules.Errors;
            namespace Sample;

            [ErrorCode(code: "base")]
            public partial record OpenError : ModuleError
            {
                public partial OpenError();
            }

            [ErrorCode(code: "local")]
            public sealed partial record LocalError : ModuleError
            {
                public partial LocalError();
                public partial LocalError() { }
            }
            """);
        GeneratorDriver driver = CreateDriver().RunGenerators(compilation: input);
        await Assert.That(value: driver.GetRunResult().Diagnostics).IsEmpty();
        await Assert.That(value: driver.GetRunResult().GeneratedTrees).IsEmpty();
    }

    private static CSharpGeneratorDriver CreateDriver()
        => CSharpGeneratorDriver.Create(generators: [new ErrorCodeGenerator().AsSourceGenerator()]);
}
