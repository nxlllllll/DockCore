using DockCore.Agent.Modules;
using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Modules;
using DockCore.Sdk.Modules.Models;
using DockCore.Sdk.Modules.Results;
using DockCore.Sdk.Sdui.Models;
using DockCore.Shared;
using DockCore.Shared.Pipelines;
using DockCore.Shared.Transport;
using DockCore.Shared.Transport.Errors;
using DockCore.Shared.Validation;
using DockCore.Tests.Fixtures.Common;
using DockCore.Tests.Fixtures.Modules;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DockCore.Tests.Agent.Modules;

/// <summary>Проверяет запуск модулей и диспетчеризацию через контейнер агента.</summary>
public sealed class ModuleRegistrationTests
{
    private static readonly ModuleId Diagnostics = new ModuleId(Value: "core.diagnostics");

    /// <summary>Дополнительный модуль доступен через DI и реестр в одном экземпляре.</summary>
    [Test]
    public async Task AddDockModule_ShouldInitializeAndSharePluginAlongsideBuiltInModules()
    {
        HostApplicationBuilder builder = CreateHostBuilder(modules: []);
        builder.Services.AddDockModule<MinimalTestModule>();
        using IHost host = builder.Build();
        await host.StartAsync(cancellationToken: CancellationToken.None);

        IModuleRegistry registry = host.Services.GetRequiredService<IModuleRegistry>();
        MinimalTestModule plugin = host.Services.GetServices<IDockModule>().OfType<MinimalTestModule>().Single();
        await Assert.That(value: plugin.IsInitialized).IsTrue();
        using (ModuleOperationScope scope = BeginCall(registry: registry, id: plugin.Manifest.Id))
            await Assert.That(value: scope.Module).IsSameReferenceAs(expected: plugin);

        using (ModuleOperationScope scope = BeginCall(registry: registry, id: Diagnostics))
            await Assert.That(value: scope.Module).IsTypeOf<CoreDiagnosticsModule>();

        await host.StopAsync(cancellationToken: CancellationToken.None);
    }

    /// <summary>При запуске хоста модули получают общий ModuleHostInfo и обслуживают оба конвейера.</summary>
    [Test]
    public async Task Startup_ShouldShareHostAndRegisteredInstancesWithPipelines()
    {
        await using DispatchTestModule module = new DispatchTestModule(id: new ModuleId(Value: "test.module"));
        using IHost host = CreateHost(modules: [module]);
        IModuleRegistry registry = host.Services.GetRequiredService<IModuleRegistry>();
        ModuleEntry entry = registry.Find(moduleId: module.Manifest.Id)!;
        ModuleInfo original = entry.Info;
        await AssertUnavailableAsync(entry: entry, expected: ModuleState.Created);
        await host.StartAsync(cancellationToken: CancellationToken.None);

        ModuleHostInfo info = host.Services.GetRequiredService<ModuleHostInfo>();
        var screens = host.Services.GetRequiredService<IRequestHandler<SduiScreenRequest, ModuleActionResult>>();
        var actions = host.Services.GetRequiredService<IRequestHandler<SduiActionRequest, ModuleActionResult>>();
        await Assert.That(value: info.HostName).IsEqualTo(expected: Environment.MachineName);
        await Assert.That(value: info.NodeId)
            .IsEqualTo(expected: TestNode.Home);
        await Assert.That(value: module.Host).IsSameReferenceAs(expected: info);
        ModuleInfo first = registry.Modules[0];
        await Assert.That(value: first.State).IsEqualTo(expected: ModuleState.Running);
        using (ModuleOperationScope scope = BeginCall(registry: registry, id: first.Manifest.Id))
            await Assert.That(value: scope.Module).IsSameReferenceAs(expected: module);

        using (ModuleOperationScope scope = BeginCall(registry: registry, id: Diagnostics))
            await Assert.That(value: scope.Module).IsTypeOf<CoreDiagnosticsModule>();

        ModuleActionResult response = await screens.HandleAsync(
            input: new SduiScreenRequest { NodeId = info.NodeId, ModuleId = Diagnostics },
            cancellationToken: CancellationToken.None
        );
        ModuleActionSuccessResult success = (ModuleActionSuccessResult)response;
        await Assert.That(value: success.Screen.ScreenId).IsEqualTo(expected: $"node.{info.NodeId}.core.diagnostics");
        await Assert.That(value: module.Calls).IsZero();

        ModuleActionResult action = await actions.HandleAsync(
            input: new SduiActionRequest { NodeId = info.NodeId, ModuleId = module.Manifest.Id, Command = "start" },
            cancellationToken: CancellationToken.None
        );
        await Assert.That(value: action).IsSameReferenceAs(expected: module.Result);
        await Assert.That(value: module.Calls).IsEqualTo(expected: 1);

        await host.StopAsync(cancellationToken: CancellationToken.None);
        await AssertUnavailableAsync(entry: entry, expected: ModuleState.Stopped);
        await Assert.That(value: original.State).IsEqualTo(expected: ModuleState.Created);
        await Assert.That(value: first.State).IsEqualTo(expected: ModuleState.Running);
        await Assert.That(value: entry.Info.Manifest).IsSameReferenceAs(expected: original.Manifest);
    }

    /// <summary>Конвейер ждёт проверку и возвращает ошибку с адресом запроса до обращения к реестру.</summary>
    [Test]
    public async Task NodeValidation_ShouldAwaitValidatorAndReportRequestedNode()
    {
        TaskCompletionSource<ValidationError> completion = new TaskCompletionSource<ValidationError>(
            creationOptions: TaskCreationOptions.RunContinuationsAsynchronously);
        DeferredNodeValidator validator = new DeferredNodeValidator(error: completion.Task);
        HostApplicationBuilder builder = CreateHostBuilder(modules: []);
        builder.Services.Replace(descriptor: ServiceDescriptor.Singleton<IValidator<IModuleRequest>>(
            implementationInstance: validator));
        using IHost host = builder.Build();
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: TimeSpan.FromSeconds(seconds: 10));
        var screens = host.Services.GetRequiredService<IRequestHandler<SduiScreenRequest, ModuleActionResult>>();
        SduiScreenRequest request = new SduiScreenRequest
        {
            NodeId = TestNode.Other,
            ModuleId = Diagnostics,
        };

        Task<ModuleActionResult> pending = screens.HandleAsync(input: request, cancellationToken: timeout.Token);

        await Assert.That(value: pending.IsCompleted).IsFalse();
        await Assert.That(value: validator.Request).IsSameReferenceAs(expected: request);
        await Assert.That(value: validator.Token).IsEqualTo(expected: timeout.Token);
        completion.SetResult(result: new ValidationError(
            Code: TransportErrorCodes.NodeMismatch,
            Message: "Wrong node."
        ));

        ModuleActionFailedResult failure = (ModuleActionFailedResult)await pending;
        await Assert.That(value: failure.Error).IsTypeOf<NodeMismatchError>();
        await Assert.That(value: failure.Error.Code).IsEqualTo(expected: TransportErrorCodes.NodeMismatch);
        await Assert.That(value: ((NodeMismatchError)failure.Error).NodeId).IsEqualTo(expected: request.NodeId);
    }

    /// <summary>Запрос с чужим NodeId отклоняется до обращения к реестру модулей.</summary>
    [Test]
    public async Task WrongNode_ShouldBeRejectedBeforeRegistryAccess()
    {
        HostApplicationBuilder builder = CreateHostBuilder(modules: []);
        builder.Services.Replace(descriptor: ServiceDescriptor.Singleton<IModuleRegistry>(
            implementationInstance: new UnexpectedModuleRegistry()));
        using IHost host = builder.Build();
        var screens = host.Services.GetRequiredService<IRequestHandler<SduiScreenRequest, ModuleActionResult>>();
        NodeId other = TestNode.Other;

        ModuleActionResult response = await screens.HandleAsync(
            input: new SduiScreenRequest { NodeId = other, ModuleId = Diagnostics },
            cancellationToken: CancellationToken.None
        );

        ModuleActionFailedResult failure = (ModuleActionFailedResult)response;
        await Assert.That(value: failure.Error).IsEqualTo(expected: new NodeMismatchError { NodeId = other });
    }

    /// <summary>Параллельные команды к разным модулям не блокируют друг друга и возвращают свои результаты.</summary>
    [Test]
    public async Task OverlappingActions_ShouldKeepEachModuleAndResult()
    {
        TaskCompletionSource resume = new TaskCompletionSource(
            creationOptions: TaskCreationOptions.RunContinuationsAsynchronously);
        await using DispatchTestModule first = new DispatchTestModule(id: new ModuleId(Value: "first"))
        {
            ResumeExecution = resume.Task,
        };
        await using DispatchTestModule second = new DispatchTestModule(id: new ModuleId(Value: "second"));
        using IHost host = CreateHost(modules: [first, second]);
        await host.StartAsync(cancellationToken: CancellationToken.None);
        NodeId node = host.Services.GetRequiredService<ModuleHostInfo>().NodeId;
        var actions = host.Services.GetRequiredService<IRequestHandler<SduiActionRequest, ModuleActionResult>>();
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: TimeSpan.FromSeconds(seconds: 10));

        Task<ModuleActionResult> pending = actions.HandleAsync(
            input: new SduiActionRequest { NodeId = node, ModuleId = first.Manifest.Id, Command = "start" },
            cancellationToken: timeout.Token
        );
        ModuleActionResult completed = await actions.HandleAsync(
            input: new SduiActionRequest { NodeId = node, ModuleId = second.Manifest.Id, Command = "stop" },
            cancellationToken: timeout.Token
        );

        await Assert.That(value: pending.IsCompleted).IsFalse();
        resume.SetResult();
        await Assert.That(value: await pending).IsSameReferenceAs(expected: first.Result);
        await Assert.That(value: completed).IsSameReferenceAs(expected: second.Result);
        await Assert.That(value: first.ActionContext!.Command).IsEqualTo(expected: "start");
        await Assert.That(value: second.ActionContext!.Command).IsEqualTo(expected: "stop");
        await host.StopAsync(cancellationToken: CancellationToken.None);
    }

    /// <summary>Дублирующийся идентификатор модуля срывает запуск до инициализации любого модуля.</summary>
    [Test]
    public async Task DuplicateId_ShouldPreventStartupBeforeAnyModuleIsInitialized()
    {
        await using DispatchTestModule module = new DispatchTestModule(id: Diagnostics);
        using IHost host = CreateHost(modules: [module]);

        InvalidOperationException? error = await Assert.ThrowsAsync<InvalidOperationException>(
            action: async () => await host.StartAsync(cancellationToken: CancellationToken.None));

        await Assert.That(value: error!.Message).Contains(expected: module.Manifest.Id.Value);
        await Assert.That(value: module.Host).IsNull();
    }

    /// <summary>Сбой инициализации одного модуля переводит его в Faulted и не мешает запуску остальных.</summary>
    [Test]
    public async Task FailedInitialization_ShouldIsolateFailureAndContinueStartup()
    {
        await using DispatchTestModule first = new DispatchTestModule(id: new ModuleId(Value: "first"));
        await using DispatchTestModule second = new DispatchTestModule(id: new ModuleId(Value: "second"))
        {
            InitializationError = new InvalidOperationException(message: "Initialization failed."),
        };
        using IHost host = CreateHost(modules: [first, second]);
        IModuleRegistry registry = host.Services.GetRequiredService<IModuleRegistry>();

        await host.StartAsync(cancellationToken: CancellationToken.None);
        await Assert.That(value: first.Host).IsNotNull();
        using (ModuleOperationScope scope = BeginCall(registry: registry, id: first.Manifest.Id))
            await Assert.That(value: scope.Module).IsSameReferenceAs(expected: first);

        ModuleEntry failed = registry.Find(moduleId: second.Manifest.Id)!;
        await AssertUnavailableAsync(entry: failed, expected: ModuleState.Faulted);
        using (ModuleOperationScope scope = BeginCall(registry: registry, id: Diagnostics))
            await Assert.That(value: scope.Module).IsTypeOf<CoreDiagnosticsModule>();

        await host.StopAsync(cancellationToken: CancellationToken.None);
        await AssertUnavailableAsync(entry: failed, expected: ModuleState.Stopped);
    }

    private static ModuleOperationScope BeginCall(IModuleRegistry registry, ModuleId id)
        => registry.Find(moduleId: id)!.TryBeginCall(cancellationToken: CancellationToken.None, state: out _)!;

    private static async Task AssertUnavailableAsync(ModuleEntry entry, ModuleState expected)
    {
        using ModuleOperationScope? scope = entry.TryBeginCall(
            cancellationToken: CancellationToken.None, state: out ModuleState state);
        await Assert.That(value: scope).IsNull();
        await Assert.That(value: state).IsEqualTo(expected: expected);
    }

    private static IHost CreateHost(IDockModule[] modules)
        => CreateHostBuilder(modules: modules).Build();

    private static HostApplicationBuilder CreateHostBuilder(IDockModule[] modules)
    {
        HostApplicationBuilder builder = Host.CreateApplicationBuilder();
        builder.AddDockCoreDefaults();
        builder.Logging.ClearProviders();
        foreach (IDockModule module in modules)
            builder.Services.AddSingleton(implementationInstance: module);

        builder.Services.AddSingleton(implementationInstance: TestNode.Home);
        builder.Services.AddDockCoreModules();
        return builder;
    }
}
