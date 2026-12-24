using System.Text.Json;
using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Modules.Enums;
using DockCore.Sdk.Modules.Models;
using DockCore.Shared;
using DockCore.Shared.Transport;

namespace DockCore.Tests;

/// <summary>Проверяет передачу сведений об узле и его модулях при регистрации.</summary>
public sealed class RegisterNodeRequestTests
{
    private static readonly JsonSerializerOptions Options = new JsonSerializerOptions().AddDockCoreJsonContracts();

    private static string CreateRegistration(string stateName)
        => $$"""
            {
              "node": {
                "nodeId": "home-pc", "hostName": "Home-PC", "platform": "linux",
                "agentVersion": "2.3.4.5", "sdkVersion": "1.2.3.4"
              },
              "modules": [{
                "manifest": {
                  "id": "core.diagnostics", "displayName": "Diagnostics", "version": "3.0.0.1",
                  "minSdkVersion": "1.0.0.0", "supportedPlatforms": "windows, linux"
                },
                "state": "{{stateName}}"
              }]
            }
            """;

    /// <summary>Состояние модуля нельзя составить из нескольких имён.</summary>
    [Test]
    [Arguments(values: "running, stopped")]
    [Arguments(values: "initializing, running")]
    [Arguments(values: "running, running")]
    public void Registration_ShouldRejectCombinedStates(string stateName)
        => Assert.Throws<JsonException>(action: () => Read(json: CreateRegistration(stateName: stateName)));

    /// <summary>Регистрация сохраняет сведения об узле, манифест и строковое состояние модуля.</summary>
    [Test]
    [Arguments(values: [ModuleState.Created, "created"])]
    [Arguments(values: [ModuleState.Initializing, "initializing"])]
    [Arguments(values: [ModuleState.Running, "running"])]
    [Arguments(values: [ModuleState.Stopping, "stopping"])]
    [Arguments(values: [ModuleState.Stopped, "stopped"])]
    [Arguments(values: [ModuleState.Faulted, "faulted"])]
    public async Task Registration_ShouldRoundTripNodeAndModuleInfo(ModuleState state, string stateName)
    {
        RegisterNodeRequest request = Read(json: CreateRegistration(stateName: stateName));
        await Assert.That(value: request.Node.NodeId).IsEqualTo(expected: new NodeId(Value: "home-pc"));
        await Assert.That(value: request.Node.HostName).IsEqualTo(expected: "Home-PC");
        await Assert.That(value: request.Node.Platform).IsEqualTo(expected: ModulePlatforms.Linux);
        await Assert.That(value: request.Node.AgentVersion).IsEqualTo(expected: new Version(version: "2.3.4.5"));
        await Assert.That(value: request.Node.SdkVersion).IsEqualTo(expected: new Version(version: "1.2.3.4"));
        ModuleInfo info = request.Modules.Single();
        await Assert.That(value: info.State).IsEqualTo(expected: state);
        ModuleManifest module = info.Manifest;
        await Assert.That(value: module.Id).IsEqualTo(expected: new ModuleId(Value: "core.diagnostics"));
        await Assert.That(value: module.Version).IsEqualTo(expected: new Version(version: "3.0.0.1"));
        await Assert.That(value: module.SupportedPlatforms)
            .IsEqualTo(expected: ModulePlatforms.Windows | ModulePlatforms.Linux);

        JsonElement json = JsonSerializer.SerializeToElement(value: request, options: Options);
        JsonElement item = json.GetProperty(propertyName: "modules")[0];
        await Assert.That(value: item.GetProperty(propertyName: "state").GetString()).IsEqualTo(expected: stateName);
        RegisterNodeRequest restored = Read(json: json.GetRawText());
        await Assert.That(value: restored.Node).IsEqualTo(expected: request.Node);
        await Assert.That(value: restored.Modules.Single()).IsEqualTo(expected: info);
    }

    /// <summary>У каждого модуля обязательны вложенный манифест и известное строковое состояние.</summary>
    [Test]
    [Arguments(values: """{"id":"core","displayName":"Core","version":"1.0.0.0"}""")]
    [Arguments(values: """{"state":"running"}""")]
    [Arguments(values: """{"manifest":null,"state":"running"}""")]
    [Arguments(values: """{"manifest":{"id":"core","displayName":"Core","version":"1.0.0.0"}}""")]
    [Arguments(values: """{"manifest":{"id":"core","displayName":"Core","version":"1.0.0.0"},"state":null}""")]
    [Arguments(values: """{"manifest":{"id":"core","displayName":"Core","version":"1.0.0.0"},"state":2}""")]
    [Arguments(values: """{"manifest":{"id":"core","displayName":"Core","version":"1.0.0.0"},"state":"other"}""")]
    public void MalformedModuleInfo_ShouldFailAsInvalidJson(string json)
        => Assert.Throws<JsonException>(
            action: () => JsonSerializer.Deserialize<ModuleInfo>(json: json, options: Options));

    /// <summary>Неизвестная платформа узла и пустой список модулей допустимы.</summary>
    [Test]
    public async Task Registration_ShouldAllowUnknownPlatformAndNoModules()
    {
        const string Input = """
            {
              "node": {
                "nodeId":"pc", "hostName":"PC", "platform":"none",
                "agentVersion":"1.0.0.0", "sdkVersion":"1.0.0.0"
              },
              "modules":[]
            }
            """;
        RegisterNodeRequest request = Read(json: Input);
        await Assert.That(value: request.Node.Platform).IsEqualTo(expected: ModulePlatforms.None);
        await Assert.That(value: request.Modules).IsEmpty();

        JsonElement json = JsonSerializer.SerializeToElement(value: request, options: Options);
        await Assert.That(value: json.GetProperty(propertyName: "modules").GetArrayLength()).IsEqualTo(expected: 0);
    }

    /// <summary>При записи каждый элемент списка должен содержать сведения о модуле.</summary>
    [Test]
    public void Registration_ShouldRejectNullModuleOnWrite()
    {
        RegisterNodeRequest request = Read(json: CreateRegistration(stateName: "running"));
        RegisterNodeRequest invalid = request with { Modules = [.. request.Modules, null!] };

        Assert.Throws<JsonException>(action: () => JsonSerializer.Serialize(value: invalid, options: Options));
    }

    /// <summary>Регистрация требует корректный узел и список модулей без null.</summary>
    [Test]
    [Arguments(values: """{"modules":[]}""")]
    [Arguments(values: """{"node":{},"modules":[]}""")]
    [Arguments(values: """{"node":{"nodeId":"pc","hostName":"PC","platform":"linux","agentVersion":"1.0.0.0","sdkVersion":"1.0.0.0"}}""")]
    [Arguments(values: """{"node":{"nodeId":"pc","hostName":"PC","platform":"linux","agentVersion":"1.0","sdkVersion":"1.0.0.0"},"modules":[]}""")]
    [Arguments(values: """{"node":{"nodeId":"pc","hostName":"PC","platform":"linux","agentVersion":"1.0.0.0","sdkVersion":"1.0.0.0"},"modules":[null]}""")]
    [Arguments(values: """{"node":{"nodeId":"pc","hostName":"PC","platform":"linux","agentVersion":"1.0.0.0","sdkVersion":"1.0.0.0"},"modules":[{"manifest":{"id":"core","displayName":"Core","version":"1.0.0.0"},"state":"running"},null]}""")]
    public void MalformedRegistration_ShouldFailAsInvalidJson(string json)
        => Assert.Throws<JsonException>(action: () => Read(json: json));

    private static RegisterNodeRequest Read(string json)
        => JsonSerializer.Deserialize<RegisterNodeRequest>(json: json, options: Options)
            ?? throw new InvalidOperationException(message: "Expected a registration request.");
}
