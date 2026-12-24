using DockCore.Sdk.Identifiers;
using DockCore.Tests.Infrastructure;
using Microsoft.CodeAnalysis;

namespace DockCore.Tests;

/// <summary>Проверяет значения идентификаторов и ограничения публичного API SDK.</summary>
public sealed class StringIdentifierTests
{
    /// <summary>Создание идентификатора требует значения.</summary>
    [Test]
    public void Constructors_ShouldRejectNull()
    {
        Assert.Throws<ArgumentNullException>(action: () => _ = new NodeId(Value: null!));
        Assert.Throws<ArgumentNullException>(action: () => _ = new ModuleId(Value: null!));
    }

    /// <summary>Пустые и пробельные строки недопустимы для обоих типов.</summary>
    [Test]
    [Arguments(values: "")]
    [Arguments(values: " \t")]
    public void Constructors_ShouldRejectBlankValues(string value)
    {
        Assert.Throws<ArgumentException>(action: () => _ = new NodeId(Value: value));
        Assert.Throws<ArgumentException>(action: () => _ = new ModuleId(Value: value));
    }

    /// <summary>Равенство учитывает тип идентификатора и регистр символов.</summary>
    [Test]
    public async Task Equality_ShouldRequireSameTypeAndExactValue()
    {
        StringIdentifier node = new NodeId(Value: "Home-PC");
        await Assert.That(value: node).IsEqualTo(expected: new NodeId(Value: "Home-PC"));
        await Assert.That(value: node).IsNotEqualTo(notExpected: new NodeId(Value: "home-pc"));
        await Assert.That(value: node).IsNotEqualTo(notExpected: new ModuleId(Value: "Home-PC"));
        await Assert.That(value: node.ToString()).IsEqualTo(expected: "Home-PC");
    }

    /// <summary>Компилятор запрещает подмену типа и обход конструктора через with.</summary>
    [Test]
    public async Task Consumer_ShouldNotMixIdentifiersOrOverwriteValue()
    {
        const string Source = """
            using DockCore.Sdk.Identifiers;

            public static class Consumer
            {
                public static void Connect(NodeId nodeId) { }
                public static void Call(ModuleId moduleId) => Connect(nodeId: moduleId);
                public static NodeId Replace(NodeId nodeId) => nodeId with { Value = "" };
            }
            """;

        string[] errors = ExternalCompilation.GetDiagnostics(source: Source)
            .Where(predicate: diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .Select(selector: diagnostic => diagnostic.Id)
            .ToArray();

        await Assert.That(value: errors).IsEquivalentTo(expected: ["CS1503", "CS0200"]);
    }
}
