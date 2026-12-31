using System.Reflection;
using DockCore.Shared.Errors;
using DockCore.Shared.Results;
using DockCore.Shared.Validation;
using DockCore.Tests.Infrastructure;
using DockCore.Validation.Generator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.Extensions.DependencyInjection;

namespace DockCore.Tests.Generators;

/// <summary>Компилирует методы потребителя и исполняет сгенерированный диспетчер проверок.</summary>
public sealed class ValidationGeneratorTests
{
    private const string Imports = """
        #nullable enable
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using DockCore.Shared.Results;
        using DockCore.Shared.Validation;
        using Microsoft.Extensions.DependencyInjection;

        namespace Consumer;

        """;

    private const string ValidatorSource = """
        class Check : Validator<string>
        {
            protected override void Validate(string request, ValidationContext context)
                => context.AddError(error: new ValidationError(Code: GetType().Name, Message: request));
        }

        """;

    /// <summary>Фильтр возвращает само объединение и сохраняет исходную ошибку.</summary>
    [Test]
    public async Task Failure_ShouldWrapOperationErrorsOnlyInCompatibleUnions()
    {
        Assembly assembly = Compile(source: ValidatorSource + """
            sealed class Target
            {
                [Validate] public RegisterNodeResult Save(string value) => throw new Exception();
                [Validate] public Task<RegisterNodeResult> Write(string value) => throw new Exception();
                [Validate] public ValueTask<RegisterNodeResult> Read(string value) => throw new Exception();
                [Validate] public AgentCallResult Query(string value) => throw new Exception();
                [Validate] public string Other(string value) => throw new Exception();
            }
            """);

        var create = GeneratedMethod(assembly: assembly, name: "CreateFailure")
            .CreateDelegate<Func<Type, OperationError, object?>>();
        var error = new ValidationFailedError(errors: [new ValidationError(Code: "bad", Message: "Bad.")]);
        Type[] types =
        [
            typeof(RegisterNodeResult),
            typeof(Task<RegisterNodeResult>),
            typeof(ValueTask<RegisterNodeResult>),
        ];
        foreach (Type type in types)
        {
            var result = (RegisterNodeResult)create(arg1: type, arg2: error)!;
            await Assert.That(value: result.Value).IsSameReferenceAs(expected: error);
        }

        await Assert.That(value: create(arg1: typeof(string), arg2: error)).IsNull();
        await Assert.That(value: create(arg1: typeof(AgentCallResult), arg2: error)).IsNull();
    }

    /// <summary>Проверяет обе формы атрибута и разделение одноимённых методов разных типов.</summary>
    [Test]
    public async Task Dispatch_ShouldUseDeclaredTypeAndExplicitOrInferredValidator()
    {
        Assembly assembly = Compile(source: ValidatorSource + """
            sealed class Other : Check { }

            sealed class NumberCheck : Validator<int>
            {
                protected override void Validate(int request, ValidationContext context)
                    => context.AddError(error: new ValidationError(Code: "number", Message: "Invalid number."));
            }

            sealed class First
            {
                [Validate<Other>] public void Save(string request) { }
                [Validate<Other>] public void Update(string request) { }
                public void Skip(string request) { }
            }

            sealed class Second
            {
                [Validate] public void Save(int request) { }
            }

            sealed class Third
            {
                public void Save(string request) { }
            }
            """);

        ServiceCollection services = new ServiceCollection();
        Register(assembly: assembly, services: services);
        Register(assembly: assembly, services: services);
        await Assert.That(value: services.Count).IsEqualTo(expected: 2);
        await Assert.That(value: services.All(predicate: static service => service.Lifetime == ServiceLifetime.Scoped))
            .IsTrue();
        using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);
        using IServiceScope scope = provider.CreateScope();
        IServiceProvider scoped = scope.ServiceProvider;

        ValidationResult first = await DispatchAsync(
            assembly: assembly, services: scoped, owner: "First", method: "Save", arguments: ["abc"]);
        ValidationResult second = await DispatchAsync(
            assembly: assembly, services: scoped, owner: "Second", method: "Save", arguments: [42]);
        ValidationResult skipped = await DispatchAsync(
            assembly: assembly, services: scoped, owner: "First", method: "Skip", arguments: []);
        ValidationResult third = await DispatchAsync(
            assembly: assembly, services: scoped, owner: "Third", method: "Save", arguments: ["abc"]);

        await Assert.That(value: first.Errors.Single()).IsEqualTo(
            expected: new ValidationError(Code: "Other", Message: "abc"));
        await Assert.That(value: second.Errors.Single().Code).IsEqualTo(expected: "number");
        await Assert.That(value: skipped.IsValid).IsTrue();
        await Assert.That(value: third.IsValid).IsTrue();
    }

    /// <summary>Отсутствующий или неверный аргумент отклоняется до разрешения валидатора.</summary>
    [Test]
    public async Task Dispatch_ShouldRejectMalformedArgumentsAndForwardCancellation()
    {
        Assembly assembly = Compile(source: ValidatorSource + """
            sealed class Unbound<T> : Check;
            sealed class Target
            {
                [Validate] public void Save(string request) { }
            }
            """);
        ServiceCollection services = new ServiceCollection();
        Register(assembly: assembly, services: services);
        using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);
        object?[][] invalid = [[], [null], [123], ["one", "two"]];
        foreach (object?[] arguments in invalid)
        {
            ValidationResult result = await DispatchAsync(
                assembly: assembly, services: provider, owner: "Target", method: "Save", arguments: arguments);
            await Assert.That(value: result.Errors.Single().Code).IsEqualTo(expected: "missing_request");
        }

        using IServiceScope scope = provider.CreateScope();
        CancellationToken token = new CancellationToken(canceled: true);
        OperationCanceledException? error = await Assert.ThrowsAsync<OperationCanceledException>(action: async () =>
            await DispatchAsync(
                assembly: assembly,
                services: scope.ServiceProvider,
                owner: "Target",
                method: "Save",
                arguments: ["test"],
                cancellationToken: token
            ));
        await Assert.That(value: error!.CancellationToken).IsEqualTo(expected: token);
    }

    /// <summary>Без атрибутов диспетчер ничего не регистрирует и пропускает вызов.</summary>
    [Test]
    public async Task UnmarkedMethods_ShouldNotRegisterValidators()
    {
        Assembly assembly = Compile(source: ValidatorSource + "sealed class Target { public void Save() { } }");
        ServiceCollection services = new ServiceCollection();
        Register(assembly: assembly, services: services);
        await Assert.That(value: services.Count).IsZero();
        using ServiceProvider provider = services.BuildServiceProvider();
        ValidationResult result = await DispatchAsync(
            assembly: assembly, services: provider, owner: "Target", method: "Save", arguments: []);
        await Assert.That(value: result.IsValid).IsTrue();
    }

    /// <summary>Ошибочные и неоднозначные объявления получают диагностику на методе.</summary>
    [Test]
    [Arguments(values: ["[Validate] public void Save() { }", "", "DCVAL001"])]
    [Arguments(values: ["[Validate] public void Save(string x, int y) { }", "", "DCVAL001"])]
    [Arguments(values: ["[Validate] public void Save(string x) { } public void Save(int x) { }", "", "DCVAL001"])]
    [Arguments(values: ["[Validate] public void Save(int x) { }", "", "DCVAL002"])]
    [Arguments(values: ["[Validate] public void Save(string x) { }", "class Other : Check { }", "DCVAL003"])]
    [Arguments(values: ["[Validate<Check>] public void Save(int x) { }", "", "DCVAL004"])]
    [Arguments(values: ["[Validate<V>] public void Save(string x) { }", "abstract class V : Check;", "DCVAL004"])]
    [Arguments(values: ["[Validate<V>] public void Save(string x) { }", "class V : Check { private V() { } }",
        "DCVAL004"])]
    [Arguments(values: ["[Validate, Validate<Check>] public void Save(string x) { }", "", "DCVAL005"])]
    public async Task InvalidDeclaration_ShouldReportDiagnostic(string method, string extra, string expected)
    {
        string source = ValidatorSource + $$"""
            {{extra}}
            sealed class Target { {{method}} }
            """;
        Run(source: source, diagnostics: out Diagnostic[] diagnostics);
        Diagnostic diagnostic = diagnostics.Single();
        await Assert.That(value: diagnostic.Id).IsEqualTo(expected: expected);
        await Assert.That(value: diagnostic.Severity).IsEqualTo(expected: DiagnosticSeverity.Error);
        Location location = diagnostic.Location;
        string target = location.SourceTree!.GetText().ToString(span: location.SourceSpan);
        await Assert.That(value: target).IsEqualTo(expected: "Save");
    }

    /// <summary>Повторный обобщённый атрибут Validate также получает диагностику DCVAL005.</summary>
    [Test]
    public async Task DuplicateGenericValidateAttribute_ShouldReportDcval005()
    {
        string source = ValidatorSource + """
            class Other : Check { }
            sealed class Target
            {
                [Validate<Check>, Validate<Other>] public void Save(string x) { }
            }
            """;
        Run(source: source, diagnostics: out Diagnostic[] diagnostics);
        Diagnostic diagnostic = diagnostics.Single(predicate: static item => String.Equals(
            a: item.Id,
            b: "DCVAL005",
            comparisonType: StringComparison.Ordinal
        ));
        await Assert.That(value: diagnostic.Severity).IsEqualTo(expected: DiagnosticSeverity.Error);
        Location location = diagnostic.Location;
        string target = location.SourceTree!.GetText().ToString(span: location.SourceSpan);
        await Assert.That(value: target).IsEqualTo(expected: "Save");
    }

    private static Compilation Run(string source, out Diagnostic[] diagnostics)
    {
        CSharpCompilation input = ExternalCompilation.Create(source: Imports + source);
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            generators: [new ValidationGenerator().AsSourceGenerator()]);
        driver.RunGeneratorsAndUpdateCompilation(
            compilation: input, outputCompilation: out Compilation output, diagnostics: out var reported);
        diagnostics = reported.Concat(second: output.GetDiagnostics())
            .Where(predicate: static item => item.Severity is DiagnosticSeverity.Error or DiagnosticSeverity.Warning)
            .ToArray();
        return output;
    }

    private static Assembly Compile(string source)
    {
        Compilation output = Run(source: source, diagnostics: out Diagnostic[] diagnostics);
        if (diagnostics.Length != 0)
            throw new InvalidOperationException(message: String.Join<Diagnostic>(separator: "\n", values: diagnostics));

        using MemoryStream stream = new MemoryStream();
        var result = output.Emit(peStream: stream);
        if (!result.Success)
            throw new InvalidOperationException(message: String.Join(separator: "\n", values: result.Diagnostics));

        return System.Reflection.Assembly.Load(rawAssembly: stream.ToArray());
    }

    private static MethodInfo GeneratedMethod(Assembly assembly, string name)
        => assembly.GetType(name: "DockCore.Generated.GeneratedValidation", throwOnError: true)!
            .GetMethod(name: name, bindingAttr: BindingFlags.Static | BindingFlags.NonPublic)!;

    private static void Register(Assembly assembly, IServiceCollection services)
    {
        var register = GeneratedMethod(assembly: assembly, name: "AddGeneratedValidators")
            .CreateDelegate<Action<IServiceCollection>>();
        register(obj: services);
    }

    private static async ValueTask<ValidationResult> DispatchAsync(
        Assembly assembly,
        IServiceProvider services,
        string owner,
        string method,
        object?[] arguments,
        CancellationToken cancellationToken = default)
    {
        MethodInfo target = assembly.GetType(name: $"Consumer.{owner}", throwOnError: true)!.GetMethod(name: method)!;
        var dispatch = GeneratedMethod(assembly: assembly, name: "ValidateAsync")
            .CreateDelegate<Func<MethodInfo, IServiceProvider, IReadOnlyList<object?>,
                CancellationToken, ValueTask<ValidationResult>>>();
        return await dispatch(arg1: target, arg2: services, arg3: arguments, arg4: cancellationToken);
    }
}
