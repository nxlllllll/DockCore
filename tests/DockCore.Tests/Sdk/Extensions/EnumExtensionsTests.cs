using System.Diagnostics.Tracing;
using System.Reflection.Metadata;
using System.Runtime.InteropServices.ComTypes;
using DockCore.Sdk;
using DockCore.Sdk.Modules.Enums;

namespace DockCore.Tests.Sdk.Extensions;

/// <summary>Проверяет подсчёт битов в значениях перечислений.</summary>
public sealed class EnumExtensionsTests
{
    /// <summary>Ноль, один бит и несколько битов различаются независимо от имени.</summary>
    [Test]
    [Arguments(values: [ModulePlatforms.None, 0])]
    [Arguments(values: [ModulePlatforms.MacOs, 1])]
    [Arguments(values: [ModulePlatforms.Windows | ModulePlatforms.Linux, 2])]
    [Arguments(values: [ModulePlatforms.All, 3])]
    [Arguments(values: [(ModulePlatforms)(-1), 32])]
    public async Task Flags_ShouldMatchSetBits(ModulePlatforms value, int count)
    {
        await Assert.That(value: value.CountSetBits()).IsEqualTo(expected: count);
        await Assert.That(value: value.IsSingleFlag()).IsEqualTo(expected: count == 1);
        await Assert.That(value: value.IsMultiFlag()).IsEqualTo(expected: count > 1);
    }

    /// <summary>Подсчёт сохраняет все биты базового типа каждой ширины.</summary>
    [Test]
    public async Task CountSetBits_ShouldPreserveUnderlyingWidth()
    {
        await Assert.That(value: ((SignatureTypeCode)byte.MaxValue).CountSetBits()).IsEqualTo(expected: 8);
        await Assert.That(value: ((TYPEFLAGS)short.MinValue).CountSetBits()).IsEqualTo(expected: 1);
        await Assert.That(value: ((ModulePlatforms)(-1)).CountSetBits()).IsEqualTo(expected: 32);
        await Assert.That(value: EventKeywords.All.CountSetBits()).IsEqualTo(expected: 64);
    }

    /// <summary>Старший бит знакового перечисления учитывается один раз.</summary>
    [Test]
    public async Task SignedFlag_ShouldNotExtendSign()
    {
        await Assert.That(value: FileOptions.WriteThrough.CountSetBits()).IsEqualTo(expected: 1);
        await Assert.That(value: FileOptions.WriteThrough.IsSingleFlag()).IsTrue();
        await Assert.That(value: FileOptions.WriteThrough.IsMultiFlag()).IsFalse();
    }
}
