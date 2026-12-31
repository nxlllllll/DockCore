using System.Text.Json;
using DockCore.Sdk.Modules.Enums;
using DockCore.Sdk.Sdui.Enums;
using DockCore.Sdk.Serialization;
using DockCore.Tests.Fixtures.Json;

namespace DockCore.Tests.Sdk.Serialization;

/// <summary>Проверяет строковые значения перечислений и комбинации флагов в JSON.</summary>
public sealed class EnumJsonConverterTests
{
    private static readonly JsonSerializerOptions Options = DockCoreJsonConfigurator.CreateOptions();

    /// <summary>Обычное перечисление принимает только одно имя без учёта регистра.</summary>
    [Test]
    public async Task SingleValue_ShouldNormalizeCase()
    {
        SduiTone tone = JsonSerializer.Deserialize<SduiTone>(json: "\"oK\"", options: Options);
        await Assert.That(value: tone).IsEqualTo(expected: SduiTone.Ok);
        await Assert.That(value: JsonSerializer.Serialize(value: tone, options: Options)).IsEqualTo(expected: "\"ok\"");
    }

    /// <summary>Запрет комбинаций действует и для экранированных запятых.</summary>
    [Test]
    [Arguments(values: "\"accent, ok\"")]
    [Arguments(values: "\"accent\\u002cok\"")]
    [Arguments(values: "\"ok,\"")]
    [Arguments(values: "\"2\"")]
    [Arguments(values: "2")]
    public void SingleValue_ShouldRejectInvalidInput(string json)
        => Assert.Throws<JsonException>(action: () =>
            JsonSerializer.Deserialize<SduiTone>(json: json, options: Options));

    /// <summary>Имя набора принимается при чтении, а при записи перечисляются его флаги.</summary>
    [Test]
    [Arguments(values: ["none", ModulePlatforms.None, "none"])]
    [Arguments(values: ["MACOS", ModulePlatforms.MacOs, "macOs"])]
    [Arguments(values: ["linux, windows", ModulePlatforms.Windows | ModulePlatforms.Linux, "windows, linux"])]
    [Arguments(values: ["windows, linux, macOs", ModulePlatforms.All, "windows, linux, macOs"])]
    [Arguments(values: ["all", ModulePlatforms.All, "windows, linux, macOs"])]
    public async Task Flags_ShouldWriteIndividualNames(string input, ModulePlatforms expected, string output)
    {
        ModulePlatforms value = JsonSerializer.Deserialize<ModulePlatforms>(json: $"\"{input}\"", options: Options);
        await Assert.That(value: value).IsEqualTo(expected: expected);
        string json = JsonSerializer.Serialize(value: value, options: Options);
        await Assert.That(value: json).IsEqualTo(expected: $"\"{output}\"");
    }

    /// <summary>Флаги читаются только по известным именам.</summary>
    [Test]
    [Arguments(values: "\"windows, other\"")]
    [Arguments(values: "\"1\"")]
    [Arguments(values: "1")]
    public void Flags_ShouldRejectInvalidInput(string json)
        => Assert.Throws<JsonException>(action: () =>
            JsonSerializer.Deserialize<ModulePlatforms>(json: json, options: Options));

    /// <summary>Неизвестный бит нельзя потерять при записи известного флага.</summary>
    [Test]
    [Arguments(values: (ModulePlatforms)8)]
    [Arguments(values: (ModulePlatforms)9)]
    public void Flags_ShouldRejectUnknownBits(ModulePlatforms value)
        => Assert.Throws<JsonException>(action: () => JsonSerializer.Serialize(value: value, options: Options));

    /// <summary>Старший бит знакового типа сохраняется при разложении комбинации.</summary>
    [Test]
    public async Task Flags_ShouldRoundTripSignedHighBit()
    {
        const FileOptions Value = FileOptions.Asynchronous | FileOptions.WriteThrough;
        string json = JsonSerializer.Serialize(value: Value, options: Options);
        await Assert.That(value: json).IsEqualTo(expected: "\"asynchronous, writeThrough\"");
        await Assert.That(value: JsonSerializer.Deserialize<FileOptions>(json: json, options: Options))
            .IsEqualTo(expected: Value);
    }

    /// <summary>Явное имя сохраняется, а псевдоним не дублирует бит.</summary>
    [Test]
    public async Task Flags_ShouldPreserveCustomNamesAndDeduplicateAliases()
    {
        string json = JsonSerializer.Serialize(value: SamplePermissions.All, options: Options);
        await Assert.That(value: json).IsEqualTo(expected: "\"read-only, write\"");
        await Assert.That(value: JsonSerializer.Deserialize<SamplePermissions>(json: json, options: Options))
            .IsEqualTo(expected: SamplePermissions.All);
    }

    /// <summary>Имена ключей подчиняются тем же правилам, что и строковые значения.</summary>
    [Test]
    public async Task DictionaryKeys_ShouldRespectFlagsAttribute()
    {
        Assert.Throws<JsonException>(action: () => JsonSerializer.Deserialize<Dictionary<SduiTone, int>>(
            json: """{"accent, ok":1}""", options: Options));

        Dictionary<ModulePlatforms, int>? map = JsonSerializer.Deserialize<Dictionary<ModulePlatforms, int>>(
            json: """{"all":1}""", options: Options);
        await Assert.That(value: map![ModulePlatforms.All]).IsEqualTo(expected: 1);
        string json = JsonSerializer.Serialize(value: map, options: Options);
        await Assert.That(value: json).IsEqualTo(expected: """{"windows, linux, macOs":1}""");
    }
}
