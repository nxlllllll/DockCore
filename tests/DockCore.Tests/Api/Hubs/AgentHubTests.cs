using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using DockCore.ControlPlane.Api.Hubs.Agents;
using DockCore.ControlPlane.Api.Nodes.Models;
using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Modules.Enums;
using DockCore.Sdk.Modules.Models;
using DockCore.Sdk.Results;
using DockCore.Shared;
using DockCore.Shared.Errors;
using DockCore.Shared.Results;
using DockCore.Shared.Transport;
using DockCore.Shared.Transport.Methods;
using DockCore.Shared.Validation;
using DockCore.Tests.Fixtures.Common;
using DockCore.Tests.Fixtures.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Hosting;

namespace DockCore.Tests.Api.Hubs;

/// <summary>Проверяет регистрацию через HTTPS на хабе Control Plane.</summary>
public sealed class AgentHubTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(seconds: 30);

    /// <summary>Агент регистрирует модули, после остановки сведения остаются в реестре.</summary>
    [Test]
    public async Task Agent_ShouldRegisterModulesAndGoOffline()
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: Timeout);
        CancellationToken token = timeout.Token;
        await using ControlPlaneServer server = new ControlPlaneServer();
        await server.StartAsync(cancellationToken: token);
        using IHost agent = server.CreateAgent();
        await agent.StartAsync(cancellationToken: token);

        string registration = await server.Log.ReadAsync(cancellationToken: token);
        RegisteredNode node = server.Registry.Nodes.Single();
        await Assert.That(value: node.Id).IsEqualTo(expected: TestNode.Home);
        await Assert.That(value: node.IsOnline).IsTrue();
        await Assert.That(value: node.Modules.Single().Manifest.Id.Value).IsEqualTo(expected: "core.diagnostics");
        await Assert.That(value: registration).Contains(expected: TestNode.Id);
        await Assert.That(value: registration).Contains(expected: "core.diagnostics (Running)");

        await agent.StopAsync(cancellationToken: token);
        string offline = await server.Log.ReadAsync(cancellationToken: token);
        await Assert.That(value: offline).Contains(expected: $"{TestNode.Id} is offline");
        await Assert.That(value: server.Registry.Nodes.Single()).IsEqualTo(expected: node with { Connection = null });
    }

    /// <summary>Без действительного токена хаб запрещает подключение.</summary>
    [Test]
    [Arguments(values: null)]
    [Arguments(values: "invalid-token")]
    public async Task InvalidCredentials_ShouldRejectConnection(string? accessToken)
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: Timeout);
        await using ControlPlaneServer server = new ControlPlaneServer();
        await server.StartAsync(cancellationToken: timeout.Token);
        await using HubConnection client = server.CreateClient(token: accessToken);

        HttpRequestException? error = await Assert.ThrowsAsync<HttpRequestException>(
            action: async () => await client.StartAsync(cancellationToken: timeout.Token));
        await Assert.That(value: error!.StatusCode).IsEqualTo(expected: HttpStatusCode.Unauthorized);
        await Assert.That(value: server.Registry.Nodes).IsEmpty();
    }

    /// <summary>Переданный в JSON идентификатор не меняет узел из аутентифицированного подключения.</summary>
    [Test]
    public async Task Registration_ShouldIgnoreNodeIdFromPayload()
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: Timeout);
        await using ControlPlaneServer server = new ControlPlaneServer();
        await server.StartAsync(cancellationToken: timeout.Token);
        await using HubConnection client = server.CreateClient();
        await client.StartAsync(cancellationToken: timeout.Token);
        JsonSerializerOptions options = new JsonSerializerOptions().AddDockCoreJsonContracts();
        JsonNode payload = JsonSerializer.SerializeToNode(value: CreateRequest(), options: options)!;
        payload["node"]!["nodeId"] = TestNode.OtherId;

        RegisterNodeResult result = await client.InvokeAsync<RegisterNodeResult>(
            methodName: RegisterNodeMethod.Instance.Name,
            arg1: payload,
            cancellationToken: timeout.Token
        );

        await Assert.That(value: result.IsSuccess).IsTrue();
        await Assert.That(value: server.Registry.Nodes.Single().Id).IsEqualTo(expected: TestNode.Home);
    }

    /// <summary>Перевод строки в ID модуля не создаёт новую строку журнала.</summary>
    [Test]
    public async Task Registration_ShouldKeepModuleIdsOnOneLogLine()
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: Timeout);
        await using ControlPlaneServer server = new ControlPlaneServer();
        await server.StartAsync(cancellationToken: timeout.Token);
        await using HubConnection client = server.CreateClient();
        await client.StartAsync(cancellationToken: timeout.Token);
        RegisterNodeRequest request = CreateRequest() with { Modules = [CreateModule(id: "first\r\nsecond")] };

        RegisterNodeResult result = await client.InvokeAsync<RegisterNodeResult>(
            methodName: RegisterNodeMethod.Instance.Name,
            arg1: request,
            cancellationToken: timeout.Token
        );

        await Assert.That(value: result.IsSuccess).IsTrue();
        string message = await server.Log.ReadAsync(cancellationToken: timeout.Token);
        await Assert.That(value: message).Contains(expected: "first second (Faulted)");
    }

    /// <summary>Из двух одновременных регистраций на одном соединении успешна только одна.</summary>
    [Test]
    public async Task ParallelRegistrations_ShouldAcceptOnlyOneRequest()
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: Timeout);
        CancellationToken token = timeout.Token;
        await using ControlPlaneServer server = new ControlPlaneServer();
        await server.StartAsync(cancellationToken: token);
        await using HubConnection client = server.CreateClient();
        await client.StartAsync(cancellationToken: token);
        RegisterNodeRequest request = CreateRequest();

        Task<RegisterNodeResult> first = client.InvokeAsync<RegisterNodeResult>(
            methodName: RegisterNodeMethod.Instance.Name, arg1: request, cancellationToken: token);
        Task<RegisterNodeResult> second = client.InvokeAsync<RegisterNodeResult>(
            methodName: RegisterNodeMethod.Instance.Name, arg1: request, cancellationToken: token);
        RegisterNodeResult[] results = await Task.WhenAll<RegisterNodeResult>(tasks: [first, second]);

        await Assert.That(value: results.Count(predicate: static result => result.IsSuccess)).IsEqualTo(expected: 1);
        var failureResult = results.Single(predicate: static result => result.IsFailure);
        var error = (OperationError)failureResult.Case;
        await Assert.That(value: error).IsTypeOf<AlreadyRegisteredError>();
        await Assert.That(value: error!.Code).IsEqualTo(expected: "already_registered");
        await Assert.That(value: error.Message).IsEqualTo(expected: "Node is already registered on this connection.");
        await Assert.That(value: server.Registry.Nodes.Single().IsOnline).IsTrue();
    }

    /// <summary>После ошибки валидации можно исправить запрос на том же подключении.</summary>
    [Test]
    [Arguments(values: [true, false])]
    [Arguments(values: [false, true])]
    [Arguments(values: [true, true])]
    public async Task InvalidRegistration_ShouldAllowCorrectionBeforeFirstSuccess(bool platform, bool duplicate)
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: Timeout);
        CancellationToken token = timeout.Token;
        await using ControlPlaneServer server = new ControlPlaneServer();
        await server.StartAsync(cancellationToken: token);
        await using HubConnection client = server.CreateClient();
        await client.StartAsync(cancellationToken: token);

        RegisterNodeRequest request = CreateRequest();
        RegisterNodeRequest invalid = request;
        List<ValidationError> expected = [];
        if (platform)
        {
            invalid = invalid with
            {
                Node = request.Node with { Platform = ModulePlatforms.Linux | ModulePlatforms.Windows },
            };
            expected.Add(item: NodeValidationErrors.InvalidPlatform);
        }

        if (duplicate)
        {
            invalid = invalid with { Modules = [CreateModule(id: "core"), CreateModule(id: "core")] };
            expected.Add(item: NodeValidationErrors.DuplicateModuleId);
        }

        string method = RegisterNodeMethod.Instance.Name.ToLowerInvariant();
        RegisterNodeResult missing = await client.InvokeAsync<RegisterNodeResult>(
            methodName: method, arg1: null, cancellationToken: token);
        await Assert.That(value: missing.Case).IsTypeOf<ValidationFailedError>();
        var missingError = (ValidationFailedError)missing.Case!;
        await Assert.That(value: missingError.Errors.Single().Code).IsEqualTo(expected: "missing_request");

        RegisterNodeResult rejected = await client.InvokeAsync<RegisterNodeResult>(
            methodName: method, arg1: invalid, cancellationToken: token);
        await Assert.That(value: rejected.Case).IsTypeOf<ValidationFailedError>();
        var failure = (ValidationFailedError)rejected.Case!;
        await Assert.That(value: failure.Code).IsEqualTo(expected: "validation_failed");
        await Assert.That(value: failure.Errors.SequenceEqual(second: expected)).IsTrue();
        await Assert.That(value: server.Registry.Nodes).IsEmpty();

        RegisterNodeRequest valid = request with { Modules = [CreateModule(id: "core"), CreateModule(id: "Core")] };
        RegisterNodeResult accepted = await client.InvokeAsync<RegisterNodeResult>(
            methodName: RegisterNodeMethod.Instance.Name, arg1: valid, cancellationToken: token);
        await Assert.That(value: accepted.IsSuccess).IsTrue();
        RegisteredNode node = server.Registry.Nodes.Single();
        await Assert.That(value: node.Info.Platform).IsEqualTo(expected: ModulePlatforms.None);
        await Assert.That(value: node.Modules).IsEquivalentTo(expected: valid.Modules);
    }

    /// <summary>Старое соединение не может перезаписать или отключить новое.</summary>
    [Test]
    public async Task ReplacedConnection_ShouldNeitherRegisterAgainNorDisconnectCurrentNode()
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(delay: Timeout);
        CancellationToken token = timeout.Token;
        await using ControlPlaneServer server = new ControlPlaneServer();
        await server.StartAsync(cancellationToken: token);
        await using HubConnection first = server.CreateClient();
        await using HubConnection second = server.CreateClient();
        await first.StartAsync(cancellationToken: token);
        RegisterNodeRequest request = CreateRequest();
        await first.InvokeAsync<RegisterNodeResult>(
            methodName: RegisterNodeMethod.Instance.Name, arg1: request, cancellationToken: token);
        await server.Log.ReadAsync(cancellationToken: token);
        string firstId = first.ConnectionId!;
        await second.StartAsync(cancellationToken: token);
        await second.InvokeAsync<RegisterNodeResult>(
            methodName: RegisterNodeMethod.Instance.Name, arg1: request, cancellationToken: token);
        await server.Log.ReadAsync(cancellationToken: token);

        RegisteredNode current = server.Registry.Nodes.Single();
        await Assert.That(value: current.Connection!.Id.Value).IsEqualTo(expected: second.ConnectionId);
        RegisterNodeResult repeated = await first.InvokeAsync<RegisterNodeResult>(
            methodName: RegisterNodeMethod.Instance.Name, arg1: request, cancellationToken: token);
        await Assert.That(value: repeated.Case).IsTypeOf<AlreadyRegisteredError>();
        await first.StopAsync(cancellationToken: token);
        string ignored = await server.Log.ReadAsync(cancellationToken: token);
        await Assert.That(value: ignored).Contains(expected: firstId);
        await Assert.That(value: server.Registry.Nodes.Single()).IsSameReferenceAs(expected: current);

        await second.StopAsync(cancellationToken: token);
        await server.Log.ReadAsync(cancellationToken: token);
        await Assert.That(value: server.Registry.Nodes.Single().IsOnline).IsFalse();
    }

    /// <summary>Валидатор отклоняет все платформы сразу и неизвестный одиночный бит.</summary>
    [Test]
    [Arguments(values: ModulePlatforms.All)]
    [Arguments(values: (ModulePlatforms)8)]
    public async Task InvalidPlatform_ShouldFailValidation(ModulePlatforms platform)
    {
        RegisterNodeRequest request = CreateRequest();
        RegisterNodeRequestValidator validator = new RegisterNodeRequestValidator();
        ValidationResult result = await validator.ValidateAsync(
            request: request with { Node = request.Node with { Platform = platform } },
            cancellationToken: CancellationToken.None
        );
        await Assert.That(value: result.Errors.Single()).IsEqualTo(expected: NodeValidationErrors.InvalidPlatform);
    }

    /// <summary>Один запрос возвращает обе ошибки, следующий начинает проверку с чистого контекста.</summary>
    [Test]
    public async Task RegistrationValidation_ShouldCollectIndependentErrorsOnce()
    {
        RegisterNodeRequest request = CreateRequest();
        RegisterNodeRequestValidator validator = new RegisterNodeRequestValidator();
        RegisterNodeRequest invalid = request with
        {
            Node = request.Node with { Platform = ModulePlatforms.Linux | ModulePlatforms.Windows },
            Modules = [CreateModule(id: "core"), CreateModule(id: "core"), CreateModule(id: "core")],
        };

        ValidationResult result = await validator.ValidateAsync(
            request: invalid,
            cancellationToken: CancellationToken.None
        );
        ValidationResult valid = await validator.ValidateAsync(
            request: request,
            cancellationToken: CancellationToken.None
        );

        await Assert.That(value: result.IsValid).IsFalse();
        await Assert.That(value: result.Errors.Length).IsEqualTo(expected: 2);
        await Assert.That(value: result.Errors[0].Code).IsEqualTo(expected: "invalid_platform");
        await Assert.That(value: result.Errors[0].PropertyName).IsEqualTo(expected: "node.platform");
        await Assert.That(value: result.Errors[1].Code).IsEqualTo(expected: "duplicate_module_id");
        await Assert.That(value: result.Errors[1].PropertyName).IsEqualTo(expected: "modules");
        await Assert.That(value: valid).IsSameReferenceAs(expected: ValidationResult.Success);
    }

    private static RegisterNodeRequest CreateRequest()
        => new RegisterNodeRequest
        {
            Node = new NodeInfo
            {
                HostName = "HOME-PC",
                Platform = ModulePlatforms.None,
                AgentVersion = new Version(major: 1, minor: 0, build: 0, revision: 0),
                SdkVersion = new Version(major: 1, minor: 0, build: 0, revision: 0),
            },
            Modules = [],
        };

    private static ModuleInfo CreateModule(string id)
        => new ModuleInfo
        {
            Manifest = new ModuleManifest
            {
                Id = new ModuleId(Value: id),
                DisplayName = id,
                Version = new Version(major: 1, minor: 0, build: 0, revision: 0),
                SupportedPlatforms = ModulePlatforms.Windows | ModulePlatforms.Linux,
            },
            State = ModuleState.Faulted,
        };
}
