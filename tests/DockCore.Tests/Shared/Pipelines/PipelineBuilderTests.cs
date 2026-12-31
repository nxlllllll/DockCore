using System.Globalization;
using DockCore.Shared.Pipelines;
using DockCore.Tests.Fixtures.Pipelines;
using DockCore.Tests.Infrastructure;
using Microsoft.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;

namespace DockCore.Tests.Shared.Pipelines;

/// <summary>Проверяет типизацию и сборку конвейеров стандартным контейнером DI.</summary>
public sealed class PipelineBuilderTests
{
    /// <summary>Конвейер без промежуточных звеньев регистрирует и возвращает терминальный обработчик напрямую.</summary>
    [Test]
    public async Task EmptyPipeline_ShouldResolveTerminalHandlerDirectly()
    {
        ServiceCollection services = new ServiceCollection();
        services.AddSingletonPipeline<int, string>().HandleWith<NumberHandler>();

        using ServiceProvider provider = services.BuildServiceProvider();
        var handler = provider.GetRequiredService<IRequestHandler<int, string>>();
        await Assert.That(value: handler).IsTypeOf<NumberHandler>();
        await Assert.That(value: await handler.HandleAsync(input: 42, cancellationToken: CancellationToken.None))
            .IsEqualTo(expected: "42");
    }

    /// <summary>Регистрация сохраняет порядок звеньев и публикует только исходный контракт конвейера.</summary>
    [Test]
    public async Task Registration_ShouldKeepOrderAndResolveOnlyOriginalContract()
    {
        ServiceCollection services = new ServiceCollection();
        var builder = services.AddSingletonPipeline<string, string>()
            .Use<BracketMiddleware>()
            .Use<BracketMiddleware>()
            .Transform<LengthMiddleware, int>();
        await Assert.That(value: services.Count).IsZero();

        builder.HandleWith<NumberHandler>();

        using ServiceProvider provider = services.BuildServiceProvider(
            options: new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        var pipeline = provider.GetRequiredService<IRequestHandler<string, string>>();
        await Assert.That(value: provider.GetService<IRequestHandler<int, string>>()).IsNull();
        await Assert.That(value: provider.GetRequiredService<IRequestHandler<string, string>>())
            .IsSameReferenceAs(expected: pipeline);
        string result = await pipeline.HandleAsync(input: "abc", cancellationToken: CancellationToken.None);
        await Assert.That(value: result).IsEqualTo(expected: "<<length=7>>");
    }

    /// <summary>Промежуточное звено может вернуть результат досрочно, не вызывая остальную цепочку.</summary>
    [Test]
    public async Task Middleware_ShouldBeAbleToSkipTheRestOfThePipeline()
    {
        ServiceCollection services = new ServiceCollection();
        services.AddSingletonPipeline<string, string>()
            .Transform<LengthMiddleware, int>()
            .HandleWith<NumberHandler>();

        using ServiceProvider provider = services.BuildServiceProvider();
        var pipeline = provider.GetRequiredService<IRequestHandler<string, string>>();
        string result = await pipeline.HandleAsync(input: String.Empty, cancellationToken: CancellationToken.None);
        await Assert.That(value: result).IsEqualTo(expected: "empty");
    }

    /// <summary>Повторная регистрация конвейера с тем же контрактом отклоняется без изменения коллекции сервисов.</summary>
    [Test]
    public async Task DuplicateRoot_ShouldRejectSecondPipelineBeforeChangingServices()
    {
        ServiceCollection services = new ServiceCollection();
        services.AddSingletonPipeline<string, string>()
            .Transform<LengthMiddleware, int>()
            .HandleWith<NumberHandler>();
        int originalCount = services.Count;

        Assert.Throws<InvalidOperationException>(action: () => services.AddSingletonPipeline<string, string>()
            .Use<BracketMiddleware>()
            .Transform<LengthMiddleware, int>()
            .HandleWith<NumberHandler>());
        await Assert.That(value: services.Count).IsEqualTo(expected: originalCount);
    }

    /// <summary>Scoped-звено в singleton-конвейере отклоняется без изменения коллекции сервисов.</summary>
    [Test]
    public async Task NonSingletonMiddleware_ShouldFailRegistrationBeforeChangingServices()
    {
        ServiceCollection services = new ServiceCollection();
        services.AddScoped<LengthMiddleware>();

        Assert.Throws<InvalidOperationException>(action: () => services.AddSingletonPipeline<string, string>()
            .Transform<LengthMiddleware, int>()
            .HandleWith<NumberHandler>());
        await Assert.That(value: services.Count).IsEqualTo(expected: 1);
    }

    /// <summary>Transient-обработчик в singleton-конвейере отклоняется без изменения коллекции сервисов.</summary>
    [Test]
    public async Task TransientHandler_ShouldFailRegistrationBeforeChangingServices()
    {
        ServiceCollection services = new ServiceCollection();
        services.AddTransient<NumberHandler>();

        Assert.Throws<InvalidOperationException>(action: () => services.AddSingletonPipeline<string, string>()
            .Transform<LengthMiddleware, int>()
            .HandleWith<NumberHandler>());
        await Assert.That(value: services.Count).IsEqualTo(expected: 1);
    }

    /// <summary>Transform требует на этапе компиляции терминальный обработчик с преобразованным типом входа.</summary>
    [Test]
    public async Task Transform_ShouldRequireMatchingHandlerAtCompileTime()
    {
        const string Source = """
            using DockCore.Shared.Pipelines;
            using Microsoft.Extensions.DependencyInjection;

            public static class Example
            {
                public static void Register(IServiceCollection services)
                {
                    services.AddSingletonPipeline<string, string>()
                        .Transform<IPipelineMiddleware<string, int, string>, int>()
                        .HandleWith<IRequestHandler<string, string>>();
                }
            }
            """;
        Diagnostic[] errors = ExternalCompilation.GetDiagnostics(source: Source)
            .Where(predicate: diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .ToArray();

        await Assert.That(value: errors.Length).IsEqualTo(expected: 1);
        await Assert.That(value: errors[0].Id).IsEqualTo(expected: "CS0311");
        await Assert.That(value: errors[0].GetMessage(formatProvider: CultureInfo.InvariantCulture))
            .Contains(expected: "HandleWith");
    }
}
