using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using DockCore.Agent.Modules;
using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Modules;
using DockCore.Sdk.Modules.Enums;
using DockCore.Sdk.Modules.Errors;
using DockCore.Sdk.Modules.Models;
using DockCore.Sdk.Modules.Results;
using DockCore.Sdk.Modules.Routing;
using DockCore.Sdk.Sdui.Models;
using DockCore.Shared;
using DockCore.Shared.Pipelines;
using DockCore.Shared.Transport;
using DockCore.Shared.Transport.Errors;
using DockCore.Tests.Fixtures.Common;
using DockCore.Tests.Fixtures.Modules;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace DockCore.Tests.Agent.Modules;

/// <summary>Проверяет маршрутизацию, передачу контекста и изоляцию сбоев модулей.</summary>
public sealed class ModulePipelineTests
{
    private const string ModuleName = "test.module";
    private static readonly ModuleId TestModuleId = new ModuleId(Value: ModuleName);
    private static readonly JsonSerializerOptions Options = new JsonSerializerOptions().AddDockCoreJsonContracts();
    private static readonly ModuleHostInfo Host = new ModuleHostInfo
    {
        NodeId = TestNode.Home,
        HostName = "HOME-PC",
        AgentVersion = new Version(major: 1, minor: 0, build: 0, revision: 0),
        OperatingSystem = new OperatingSystemInfo
        {
            Name = "Linux",
            Platform = ModulePlatforms.Linux,
            Version = new Version(major: 6, minor: 1),
            CpuArchitecture = Architecture.X64,
        },
    };

    /// <summary>Запрос экрана передаёт маршрут и токен отмены только выбранному модулю.</summary>
    [Test]
    public async Task Screen_ShouldPassRouteAndTokenOnlyToSelectedModule()
    {
        await using DispatchTestModule other = new DispatchTestModule(id: new ModuleId(Value: "TEST.MODULE"));
        await using DispatchTestModule module = new DispatchTestModule(id: TestModuleId);
        using CancellationTokenSource source = new CancellationTokenSource();
        SduiScreenRequest request = new SduiScreenRequest
        {
            NodeId = Host.NodeId,
            ModuleId = TestModuleId,
            Route = ModuleRoute.Parse(
                subPath: "logs/today",
                query: new Dictionary<string, string>(comparer: StringComparer.Ordinal) { ["tail"] = "10" }
            ),
        };

        AgentResponse response = await SendAsync(
            request: request, modules: [other, module], cancellationToken: source.Token);

        ModuleActionSuccessResult success = (ModuleActionSuccessResult)response.Result;
        await Assert.That(value: success.Screen).IsSameReferenceAs(expected: DispatchTestModule.Screen);
        await Assert.That(value: module.RenderContext!.NodeId).IsEqualTo(expected: Host.NodeId);
        await Assert.That(value: module.RenderContext.Route).IsEqualTo(expected: request.Route);
        await Assert.That(value: module.Token).IsEqualTo(expected: source.Token);
        await Assert.That(value: module.Calls).IsEqualTo(expected: 1);
        await Assert.That(value: other.Calls).IsZero();
    }

    /// <summary>Запрос команды передаёт контекст действия и возвращает исходный результат модуля.</summary>
    [Test]
    public async Task Action_ShouldForwardContextAndReturnModuleResult()
    {
        await using DispatchTestModule module = new DispatchTestModule(id: TestModuleId);
        using CancellationTokenSource source = new CancellationTokenSource();
        SduiActionRequest request = new SduiActionRequest
        {
            NodeId = Host.NodeId,
            ModuleId = TestModuleId,
            Command = "stack.stop",
            Payload = new JsonObject { ["force"] = false },
            ConfirmedInput = "test-stack",
        };

        AgentResponse response = await SendAsync(
            request: request, modules: [module], cancellationToken: source.Token);

        await Assert.That(value: response.Result).IsSameReferenceAs(expected: module.Result);
        await Assert.That(value: module.ActionContext!.NodeId).IsEqualTo(expected: Host.NodeId);
        await Assert.That(value: module.ActionContext.Command).IsEqualTo(expected: request.Command);
        await Assert.That(value: module.ActionContext.Payload).IsSameReferenceAs(expected: request.Payload);
        await Assert.That(value: module.ActionContext.ConfirmedInput).IsEqualTo(expected: request.ConfirmedInput);
        await Assert.That(value: module.Token).IsEqualTo(expected: source.Token);
        await Assert.That(value: module.Calls).IsEqualTo(expected: 1);
    }

    /// <summary>Ошибка модуля сохраняется в ответе без утечки локальных деталей в JSON.</summary>
    [Test]
    public async Task Action_ShouldPreserveModuleFailureAndKeepLocalDetailsPrivate()
    {
        await using DispatchTestModule module = new DispatchTestModule(id: TestModuleId)
        {
            Result = ModuleActionResult.ConfirmationRequired(requiredInput: "yes", providedInput: "private"),
        };

        AgentResponse response = await DispatchAsync(module: module, render: false);

        await Assert.That(value: response.Result).IsSameReferenceAs(expected: module.Result);
        string json = JsonSerializer.Serialize(value: response, options: Options);
        await Assert.That(value: json).DoesNotContain(expected: "private");
    }

    /// <summary>Проверка узла выполняется раньше поиска модуля и не вызывает модуль при несовпадении.</summary>
    [Test]
    [Arguments(values: [true, ModuleName])]
    [Arguments(values: [false, ModuleName])]
    [Arguments(values: [true, "missing"])]
    [Arguments(values: [false, "missing"])]
    public async Task WrongNode_ShouldTakePriorityOverModuleLookup(bool render, string moduleId)
    {
        await using DispatchTestModule module = new DispatchTestModule(id: TestModuleId);

        NodeId otherNode = TestNode.Other;
        AgentResponse response = await DispatchAsync(
            module: module, render: render, nodeId: otherNode, moduleId: new ModuleId(Value: moduleId));

        ModuleActionFailedResult failed = (ModuleActionFailedResult)response.Result;
        await Assert.That(value: failed.Error).IsEqualTo(expected: new NodeMismatchError { NodeId = otherNode });
        await Assert.That(value: module.Calls).IsZero();
    }

    /// <summary>Неизвестный идентификатор модуля возвращает ModuleNotFoundError с учётом регистра.</summary>
    [Test]
    [Arguments(values: true)]
    [Arguments(values: false)]
    public async Task UnknownModule_ShouldReturnRequestedIdWithoutCallingAnotherModule(bool render)
    {
        await using DispatchTestModule module = new DispatchTestModule(id: TestModuleId);

        ModuleId otherModule = new ModuleId(Value: "TEST.MODULE");
        AgentResponse response = await DispatchAsync(module: module, render: render, moduleId: otherModule);

        ModuleActionFailedResult failed = (ModuleActionFailedResult)response.Result;
        await Assert.That(value: failed.Error)
            .IsEqualTo(expected: new ModuleNotFoundError { ModuleId = otherModule });
        await Assert.That(value: module.Calls).IsZero();
    }

    /// <summary>Заранее отменённый запрос прерывается без вызова модуля.</summary>
    [Test]
    [Arguments(values: true)]
    [Arguments(values: false)]
    public async Task CancelledRequest_ShouldSkipModule(bool render)
    {
        await using DispatchTestModule module = new DispatchTestModule(id: TestModuleId);

        await Assert.ThrowsAsync<OperationCanceledException>(action: async () => await DispatchAsync(
            module: module, render: render, cancellationToken: new CancellationToken(canceled: true)));

        await Assert.That(value: module.Calls).IsZero();
    }

    /// <summary>Отмена запроса во время выполнения модуля пробрасывается как OperationCanceledException.</summary>
    [Test]
    [Arguments(values: true)]
    [Arguments(values: false)]
    public async Task RequestCancelledDuringCall_ShouldPropagateCancellation(bool render)
    {
        using CancellationTokenSource source = new CancellationTokenSource();
        await using DispatchTestModule module = new DispatchTestModule(id: TestModuleId) { OnInvoke = source.Cancel };

        await Assert.ThrowsAsync<OperationCanceledException>(action: async () => await DispatchAsync(
            module: module, render: render, cancellationToken: source.Token));

        await Assert.That(value: module.Calls).IsEqualTo(expected: 1);
    }

    /// <summary>Необработанное исключение модуля переводится в ExecutionFailedError без утечки сообщения.</summary>
    [Test]
    [Arguments(values: [true, "GetModuleScreen"])]
    [Arguments(values: [false, "ExecuteAction"])]
    public async Task ModuleException_ShouldExposeOnlyPublicFailure(bool render, string operation)
    {
        InvalidOperationException exception = new InvalidOperationException(message: "private");
        await using DispatchTestModule module = new DispatchTestModule(id: TestModuleId)
        {
            OnInvoke = () => throw exception,
        };

        AgentResponse response = await DispatchAsync(module: module, render: render);

        ModuleActionFailedResult failed = (ModuleActionFailedResult)response.Result;
        await Assert.That(value: failed.Exception).IsSameReferenceAs(expected: exception);
        ExecutionFailedError error = (ExecutionFailedError)failed.Error;
        await Assert.That(value: error.Operation).IsEqualTo(expected: operation);
        string json = JsonSerializer.Serialize(value: response, options: Options);
        await Assert.That(value: json).DoesNotContain(expected: "private");
        await Assert.That(value: json).Contains(expected: "execution_failed");
    }

    /// <summary>Внутренняя отмена внутри модуля при живом запросе трактуется как ошибка выполнения.</summary>
    [Test]
    public async Task ModuleCancellationWithoutRequestCancellation_ShouldReturnFailure()
    {
        await using DispatchTestModule module = new DispatchTestModule(id: TestModuleId)
        {
            OnInvoke = static () => throw new OperationCanceledException(),
        };

        AgentResponse response = await DispatchAsync(module: module, render: false);

        ModuleActionFailedResult failed = (ModuleActionFailedResult)response.Result;
        await Assert.That(value: failed.Error).IsTypeOf<ExecutionFailedError>();
        await Assert.That(value: failed.Exception).IsTypeOf<OperationCanceledException>();
    }

    private static async Task<AgentResponse> SendAsync<TRequest>(
        TRequest request,
        IDockModule[] modules,
        CancellationToken cancellationToken)
        where TRequest : IModuleRequest
    {
        ServiceCollection services = new ServiceCollection();
        services.AddSingleton(implementationInstance: TimeProvider.System);
        services.AddDockCoreModules();
        services.Replace(descriptor: ServiceDescriptor.Singleton(implementationInstance: Host));
        foreach (IDockModule module in modules)
            services.AddSingleton(implementationInstance: module);

        await using ServiceProvider provider = services.BuildServiceProvider(
            options: new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        IHostedService registry = provider.GetRequiredService<IHostedService>();
        await registry.StartAsync(cancellationToken: CancellationToken.None);

        var pipeline = provider.GetRequiredService<IRequestHandler<TRequest, ModuleActionResult>>();
        try
        {
            ModuleActionResult result = await pipeline.HandleAsync(
                input: request, cancellationToken: cancellationToken);
            return new AgentResponse(result: result);
        }
        finally
        {
            // После выхода из конвейера ни успешный, ни прерванный вызов не должен удерживать модуль.
            await registry.StopAsync(cancellationToken: CancellationToken.None)
                .WaitAsync(timeout: TimeSpan.FromSeconds(seconds: 5), cancellationToken: CancellationToken.None);
        }
    }

    private static async Task<AgentResponse> DispatchAsync(
        DispatchTestModule module,
        bool render,
        NodeId? nodeId = null,
        ModuleId? moduleId = null,
        CancellationToken cancellationToken = default)
    {
        nodeId ??= Host.NodeId;
        moduleId ??= module.Manifest.Id;
        if (render)
        {
            return await SendAsync(
                request: new SduiScreenRequest { NodeId = nodeId, ModuleId = moduleId },
                modules: [module],
                cancellationToken: cancellationToken
            );
        }

        return await SendAsync(
            request: new SduiActionRequest { NodeId = nodeId, ModuleId = moduleId, Command = "start" },
            modules: [module],
            cancellationToken: cancellationToken
        );
    }
}
