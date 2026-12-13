using System.Runtime.InteropServices;
using System.Text.Json;
using DockCore.Sdk;
using DockCore.Sdk.Modules;
using DockCore.Sdk.Modules.Enums;
using DockCore.Sdk.Modules.Models;
using DockCore.Sdk.Modules.Results;
using DockCore.Sdk.Modules.Routing;
using DockCore.Sdk.Sdui.Models;
using DockCore.Sdk.Sdui.Nodes;
using DockCore.Sdk.Sdui.Serialization;
using DockCore.Tests.Fixtures.Modules;

namespace DockCore.Tests;

/// <summary>
/// Проверяет контракт плагина <see cref="IDockModule"/>, маршрутизацию
/// <see cref="ModuleRoute"/> и результаты <see cref="ModuleActionResult"/>.
/// </summary>
public sealed class DockModuleContractTests
{
    private static readonly JsonSerializerOptions SerializerOptions = SduiJsonConfigurator.CreateOptions();

    [Test]
    public async Task SduiContract_ShouldDeriveFourPartVersionFromAssemblyMetadata()
    {
        Version? assemblyVersion = typeof(SduiContract).Assembly.GetName().Version;
        await Assert.That(value: assemblyVersion).IsNotNull();
        await Assert.That(value: SduiContract.Version).IsEqualTo(expected: assemblyVersion);
        await Assert.That(value: SduiContract.Version).IsEqualTo(
            expected: new Version(major: 1, minor: 0, build: 0, revision: 0)
        );

        string json = JsonSerializer.Serialize(value: SduiContract.Version, options: SerializerOptions);
        await Assert.That(value: json).IsEqualTo(expected: "\"1.0.0.0\"");
    }

    [Test]
    public async Task SduiEnvelopes_ShouldDefaultToFourPartVersion_AndRejectInvalidVersions()
    {
        SduiScreen screen = new SduiScreen
        {
            ScreenId = "test.screen",
            Title = "Test",
            Root = new DividerNode(),
        };
        SduiActionRequest request = new SduiActionRequest
        {
            NodeId = "home-pc",
            ModuleId = "core.diagnostics",
            Command = "core.ping",
        };

        await Assert.That(value: screen.ContractVersion).IsEqualTo(expected: SduiContract.Version);
        await Assert.That(value: request.ContractVersion).IsEqualTo(expected: SduiContract.Version);

        string screenJson = JsonSerializer.Serialize(value: screen, options: SerializerOptions);
        string requestJson = JsonSerializer.Serialize(value: request, options: SerializerOptions);
        await Assert.That(value: screenJson).Contains(expected: "\"contractVersion\":\"1.0.0.0\"");
        await Assert.That(value: requestJson).Contains(expected: "\"contractVersion\":\"1.0.0.0\"");

        string[] invalidVersionLiterals = ["null", "1", "\"1.0\"", "\"1.0.0\"", "\"not-a-version\""];
        foreach (string literal in invalidVersionLiterals)
        {
            string invalidScreenJson =
                $"{{\"contractVersion\":{literal},\"screenId\":\"s\"," +
                "\"title\":\"T\",\"root\":{\"type\":\"divider\"}}";
            Assert.Throws<JsonException>(action: () =>
                _ = JsonSerializer.Deserialize<SduiScreen>(json: invalidScreenJson, options: SerializerOptions)
            );

            string invalidRequestJson = $"{{\"contractVersion\":{literal},\"nodeId\":\"n\",\"moduleId\":\"m\",\"command\":\"c\"}}";
            Assert.Throws<JsonException>(action: () =>
                _ = JsonSerializer.Deserialize<SduiActionRequest>(json: invalidRequestJson, options: SerializerOptions)
            );
        }

        Assert.Throws<JsonException>(action: () =>
            _ = JsonSerializer.Serialize(value: new Version(major: 1, minor: 0), options: SerializerOptions)
        );
        Version? nullableVersion = JsonSerializer.Deserialize<Version?>(json: "null", options: SerializerOptions);
        await Assert.That(value: nullableVersion).IsNull();
        string nullJson = JsonSerializer.Serialize<Version?>(value: null, options: SerializerOptions);
        await Assert.That(value: nullJson).IsEqualTo(expected: "null");
    }

    [Test]
    [Arguments(values: null)]
    [Arguments(values: "")]
    [Arguments(values: "   ")]
    [Arguments(values: "/")]
    [Arguments(values: "///")]
    public async Task ModuleRouteParse_ShouldReturnMainSingleton_WhenSubPathAndQueryEmpty(string? subPath)
    {
        ModuleRoute route = ModuleRoute.Parse(subPath: subPath);

        await Assert.That(value: ReferenceEquals(objA: route, objB: ModuleRoute.Main)).IsTrue();
        await Assert.That(value: route.Query).IsEmpty();
    }

    [Test]
    public async Task ModuleRouteParse_ShouldReturnMainRouteWithQuery_WhenSubPathEmptyAndQueryProvided()
    {
        Dictionary<string, string> query = new Dictionary<string, string>(comparer: StringComparer.Ordinal)
        {
            [key: "window"] = "1h",
        };

        ModuleRoute route = ModuleRoute.Parse(subPath: null, query: query);
        query[key: "window"] = "24h";
        query[key: "extra"] = "mutated";

        await Assert.That(value: route).IsTypeOf<MainModuleRoute>();
        await Assert.That(value: route.Query[key: "window"]).IsEqualTo(expected: "1h");
        await Assert.That(value: route.Query.ContainsKey(key: "extra")).IsFalse();
    }

    [Test]
    public async Task ModuleRouteParse_ShouldSplitSubRouteSegments_AndPreserveQuery()
    {
        Dictionary<string, string> query = new Dictionary<string, string>(comparer: StringComparer.Ordinal)
        {
            [key: "tail"] = "200",
        };

        ModuleRoute route = ModuleRoute.Parse(subPath: " /logs//worker-jobs/ ", query: query);

        await Assert.That(value: route).IsTypeOf<SubModuleRoute>();
        SubModuleRoute subRoute = (SubModuleRoute)route;
        await Assert.That(value: subRoute.Segments).IsEquivalentTo(expected: ["logs", "worker-jobs"]);
        await Assert.That(value: subRoute.Path).IsEqualTo(expected: "logs/worker-jobs");
        await Assert.That(value: subRoute.Query[key: "tail"]).IsEqualTo(expected: "200");

        SubModuleRoute dottedFile = (SubModuleRoute)ModuleRoute.Parse(subPath: "configs/nginx.conf");
        await Assert.That(value: dottedFile.Segments).IsEquivalentTo(expected: ["configs", "nginx.conf"]);
    }

    [Test]
    [Arguments(values: "logs/../../etc/passwd")]
    [Arguments(values: "logs/./worker")]
    [Arguments(values: "logs\\..\\secret")]
    [Arguments(values: "logs\0secret")]
    [Arguments(values: "logs/worker\njobs")]
    [Arguments(values: "\r\n")]
    [Arguments(values: " \t ")]
    public void ModuleRouteParse_ShouldRejectTraversalAndForbiddenCharacters(string invalidSubPath)
        => Assert.Throws<ArgumentException>(action: () => _ = ModuleRoute.Parse(subPath: invalidSubPath));

    [Test]
    public async Task ModuleRoute_ShouldSupportStructuralEqualityAndDictionaryLookup()
    {
        Dictionary<string, string> queryA = new Dictionary<string, string>(comparer: StringComparer.Ordinal)
        {
            [key: "tail"] = "200",
            [key: "follow"] = "true",
        };
        Dictionary<string, string> queryB = new Dictionary<string, string>(comparer: StringComparer.Ordinal)
        {
            [key: "follow"] = "true",
            [key: "tail"] = "200",
        };

        ModuleRoute subA = ModuleRoute.Parse(subPath: "logs/worker-jobs", query: queryA);
        ModuleRoute subB = ModuleRoute.Parse(subPath: "/logs/worker-jobs/", query: queryB);
        ModuleRoute subReordered = ModuleRoute.Parse(subPath: "worker-jobs/logs", query: queryA);
        ModuleRoute mainA = ModuleRoute.Parse(subPath: null, query: queryA);
        ModuleRoute mainB = ModuleRoute.Parse(subPath: "/", query: queryB);

        await Assert.That(value: subA).IsEqualTo(expected: subB);
        await Assert.That(value: subA.GetHashCode()).IsEqualTo(expected: subB.GetHashCode());
        await Assert.That(value: subA.Equals(other: subReordered)).IsFalse();
        await Assert.That(value: mainA).IsEqualTo(expected: mainB);
        await Assert.That(value: mainA.GetHashCode()).IsEqualTo(expected: mainB.GetHashCode());
        await Assert.That(value: mainA.Equals(other: subA)).IsFalse();

        Dictionary<ModuleRoute, string> cache = new Dictionary<ModuleRoute, string>
        {
            [key: subA] = "sub-screen",
            [key: mainA] = "main-screen",
        };
        await Assert.That(value: cache[key: subB]).IsEqualTo(expected: "sub-screen");
        await Assert.That(value: cache[key: mainB]).IsEqualTo(expected: "main-screen");
        await Assert.That(value: cache.ContainsKey(key: subReordered)).IsFalse();
    }

    [Test]
    public async Task ModuleManifest_ShouldApplyExpectedDefaults_AndCheckPlatformFlags()
    {
        ModuleManifest crossPlatform = new ModuleManifest
        {
            Id = "core.diagnostics",
            DisplayName = "CoreDiagnostics",
            Version = new Version(major: 1, minor: 0, build: 0, revision: 0),
        };

        await Assert.That(value: crossPlatform.MinSdkVersion).IsEqualTo(expected: SduiContract.Version);
        await Assert.That(value: crossPlatform.SupportedPlatforms).IsEqualTo(expected: ModulePlatforms.All);
        await Assert.That(value: crossPlatform.SupportsPlatform(platform: ModulePlatforms.Windows)).IsTrue();
        await Assert.That(value: crossPlatform.SupportsPlatform(platform: ModulePlatforms.Linux)).IsTrue();
        await Assert.That(value: crossPlatform.SupportsPlatform(platform: ModulePlatforms.MacOs)).IsTrue();
        await Assert.That(value: crossPlatform.SupportsPlatform(platform: ModulePlatforms.None)).IsFalse();

        ModuleManifest unixOnly = crossPlatform with
        {
            SupportedPlatforms = ModulePlatforms.Linux | ModulePlatforms.MacOs,
        };
        await Assert.That(value: unixOnly.SupportsPlatform(platform: ModulePlatforms.Windows)).IsFalse();
        await Assert.That(value: unixOnly.SupportsPlatform(platform: ModulePlatforms.Linux)).IsTrue();
        await Assert.That(value: unixOnly.SupportsPlatform(platform: ModulePlatforms.MacOs)).IsTrue();
    }

    [Test]
    public async Task ModuleContexts_ShouldApplyExpectedDefaults()
    {
        ModuleRenderContext renderContext = new ModuleRenderContext
        {
            NodeId = "home-pc",
        };
        await Assert.That(value: ReferenceEquals(objA: renderContext.Route, objB: ModuleRoute.Main)).IsTrue();

        ModuleActionContext actionContext = new ModuleActionContext
        {
            NodeId = "home-pc",
            Command = "core.ping",
        };
        await Assert.That(value: actionContext.Payload).IsNull();
        await Assert.That(value: actionContext.ConfirmedInput).IsNull();
    }

    [Test]
    public async Task ModuleActionResult_Factories_ShouldCreateDedicatedTypedResults_WithFormattedMessages()
    {
        SduiScreen screen = new SduiScreen
        {
            ScreenId = "test",
            Title = "Test",
            Root = new DividerNode(),
        };

        ModuleActionSuccessResult success = ModuleActionResult.Success(screen: screen, message: "Done");
        await Assert.That(value: ReferenceEquals(objA: success.Screen, objB: screen)).IsTrue();
        await Assert.That(value: success.Message).IsEqualTo(expected: "Done");

        UnknownCommandResult unknownNoModule = ModuleActionResult.UnknownCommand(command: "foo.bar");
        await Assert.That(value: unknownNoModule.ErrorCode).IsEqualTo(expected: ModuleErrorCode.UnknownCommand);
        await Assert.That(value: unknownNoModule.Command).IsEqualTo(expected: "foo.bar");
        await Assert.That(value: unknownNoModule.Message)
            .IsEqualTo(expected: "Command 'foo.bar' is not supported by this module.");

        UnknownCommandResult unknownWithModule = ModuleActionResult.UnknownCommand(
            command: "foo.bar",
            moduleId: "docker.compose"
        );
        await Assert.That(value: unknownWithModule.Message)
            .IsEqualTo(expected: "Command 'foo.bar' is not supported by module 'docker.compose'.");

        InvalidPayloadResult invalidNoField = ModuleActionResult.InvalidPayload(reason: "body is required");
        await Assert.That(value: invalidNoField.ErrorCode).IsEqualTo(expected: ModuleErrorCode.InvalidPayload);
        await Assert.That(value: invalidNoField.FieldName).IsNull();
        await Assert.That(value: invalidNoField.Message).IsEqualTo(expected: "Invalid payload: body is required");

        InvalidPayloadResult invalidField = ModuleActionResult.InvalidPayload(
            reason: "must be positive",
            fieldName: "timeoutSeconds"
        );
        await Assert.That(value: invalidField.ErrorCode).IsEqualTo(expected: ModuleErrorCode.InvalidPayload);
        await Assert.That(value: invalidField.FieldName).IsEqualTo(expected: "timeoutSeconds");
        await Assert.That(value: invalidField.Message)
            .IsEqualTo(expected: "Invalid payload field 'timeoutSeconds': must be positive");

        ConfirmationRequiredResult confirmMissing = ModuleActionResult.ConfirmationRequired(requiredInput: "prod");
        await Assert.That(value: confirmMissing.ErrorCode).IsEqualTo(expected: ModuleErrorCode.ConfirmationRequired);
        await Assert.That(value: confirmMissing.Message)
            .IsEqualTo(expected: "Confirmation is required: enter 'prod'.");

        ConfirmationRequiredResult confirmMismatch = ModuleActionResult.ConfirmationRequired(
            requiredInput: "prod",
            providedInput: "dev"
        );
        await Assert.That(value: confirmMismatch.Message)
            .IsEqualTo(expected: "Confirmation mismatch: expected 'prod', got 'dev'.");

        Exception caughtCause;
        try
        {
            throw new InvalidOperationException(message: "Internal socket secret path");
        }
        catch (InvalidOperationException ex)
        {
            caughtCause = ex;
        }

        ExecutionFailedResult failed = ModuleActionResult.ExecutionFailed(
            operation: "docker.restart",
            reason: "daemon unreachable",
            exception: caughtCause
        );
        await Assert.That(value: failed.ErrorCode).IsEqualTo(expected: ModuleErrorCode.ExecutionFailed);
        await Assert.That(value: failed.Operation).IsEqualTo(expected: "docker.restart");
        await Assert.That(value: ReferenceEquals(objA: failed.Exception, objB: caughtCause)).IsTrue();
        await Assert.That(value: failed.Message)
            .IsEqualTo(expected: "Operation 'docker.restart' failed: daemon unreachable");

        string failedJson = JsonSerializer.Serialize(value: failed, options: SerializerOptions);
        await Assert.That(value: failedJson).DoesNotContain(expected: "exception");
        await Assert.That(value: failedJson).DoesNotContain(expected: "Internal socket secret path");
    }

    [Test]
    public void ModuleActionResult_Factories_ShouldGuardAgainstInvalidArguments()
    {
        Assert.Throws<ArgumentNullException>(action: () => _ = ModuleActionResult.Success(screen: null!));
        Assert.Throws<ArgumentException>(action: () => _ = ModuleActionResult.UnknownCommand(command: " "));
        Assert.Throws<ArgumentException>(action: () => _ = ModuleActionResult.InvalidPayload(reason: " "));
        Assert.Throws<ArgumentException>(action: () =>
            _ = ModuleActionResult.ConfirmationRequired(requiredInput: " ")
        );
        Assert.Throws<ArgumentException>(action: () =>
            _ = ModuleActionResult.ExecutionFailed(operation: " ", reason: "failed")
        );
        Assert.Throws<ArgumentException>(action: () =>
            _ = ModuleActionResult.ExecutionFailed(operation: "op", reason: " ")
        );
    }

    [Test]
    public async Task DockModule_LifecycleMethods_ShouldInitializeRenderExecuteAndDispose()
    {
        MinimalTestModule concreteModule = new MinimalTestModule();
        IDockModule module = concreteModule;
        ModuleHostInfo host = new ModuleHostInfo
        {
            NodeId = "home-pc",
            HostName = "HOME-PC",
            OperatingSystem = new OperatingSystemInfo
            {
                Platform = ModulePlatforms.Windows,
                Name = "Windows 11 Pro",
                Version = new Version(major: 10, minor: 0, build: 26100, revision: 0),
                CpuArchitecture = Architecture.X64,
                IsElevated = true,
            },
            AgentVersion = new Version(major: 0, minor: 1, build: 0, revision: 0),
        };

        await module.InitializeAsync(host: host, cancellationToken: CancellationToken.None);
        await Assert.That(value: concreteModule.IsInitialized).IsTrue();

        SduiScreen screen = await module.RenderAsync(
            context: new ModuleRenderContext { NodeId = host.NodeId },
            cancellationToken: CancellationToken.None
        );
        await Assert.That(value: screen.ScreenId).IsEqualTo(expected: "node.home-pc.test.minimal");

        ModuleActionResult actionResult = await module.ExecuteAsync(
            context: new ModuleActionContext
            {
                NodeId = host.NodeId,
                Command = "unknown.op",
            },
            cancellationToken: CancellationToken.None
        );
        await Assert.That(value: actionResult).IsTypeOf<UnknownCommandResult>();

        await module.DisposeAsync();
        await Assert.That(value: concreteModule.IsDisposed).IsTrue();
    }
}
