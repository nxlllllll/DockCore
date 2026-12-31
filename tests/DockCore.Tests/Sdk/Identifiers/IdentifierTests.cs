using DockCore.ControlPlane.Api.Nodes.Models;
using DockCore.Sdk.Identifiers;
using DockCore.Tests.Fixtures.Common;
using DockCore.Tests.Infrastructure;
using Microsoft.CodeAnalysis;

namespace DockCore.Tests.Sdk.Identifiers;

/// <summary>Проверяет значения идентификаторов и ограничения публичного API SDK.</summary>
public sealed class IdentifierTests
{
    /// <summary>Создание идентификатора требует значения.</summary>
    [Test]
    public void Constructors_ShouldRejectNull()
    {
        Assert.Throws<ArgumentNullException>(action: () => _ = new ConnectionId(Value: null!));
        Assert.Throws<ArgumentNullException>(action: () => _ = new ModuleId(Value: null!));
    }

    /// <summary>Пустые и пробельные строки недопустимы для обоих типов.</summary>
    [Test]
    [Arguments(values: "")]
    [Arguments(values: " \t")]
    public void Constructors_ShouldRejectBlankValues(string value)
    {
        Assert.Throws<ArgumentException>(action: () => _ = new ConnectionId(Value: value));
        Assert.Throws<ArgumentException>(action: () => _ = new ModuleId(Value: value));
    }

    /// <summary>Равенство учитывает тип идентификатора и регистр символов.</summary>
    [Test]
    public async Task Equality_ShouldRequireSameTypeAndExactValue()
    {
        ConnectionId connection = new ConnectionId(Value: "Home-PC");
        await Assert.That(value: connection).IsEqualTo(expected: new ConnectionId(Value: "Home-PC"));
        await Assert.That(value: connection).IsNotEqualTo(notExpected: new ConnectionId(Value: "home-pc"));
        await Assert.That(value: (object)connection).IsNotEqualTo(notExpected: new ModuleId(Value: "Home-PC"));
        await Assert.That(value: connection.ToString()).IsEqualTo(expected: "Home-PC");
    }

    /// <summary>Узел требует непустого GUID, даже при прямом вызове конструктора.</summary>
    [Test]
    public void NodeId_ShouldRejectEmptyGuid()
        => Assert.Throws<ArgumentException>(action: () => _ = new NodeId(Value: Guid.Empty));

    /// <summary>Разбор через IParsable сохраняет тип и нормализует запись GUID.</summary>
    [Test]
    public async Task Parse_ShouldCreateConcreteIdentifiers()
    {
        NodeId node = Parse<NodeId>(value: TestNode.Id.ToUpperInvariant());
        await Assert.That(value: node).IsEqualTo(expected: TestNode.Home);
        await Assert.That(value: node.ToString()).IsEqualTo(expected: TestNode.Id);
        await Assert.That(value: Parse<ModuleId>(value: "Logs")).IsEqualTo(expected: new ModuleId(Value: "Logs"));
        await Assert.That(value: ConnectionId.Parse(value: "ABC").Value).IsEqualTo(expected: "ABC");
        await Assert.That(value: ModuleId.TryParse(value: " ", result: out _)).IsFalse();
        Assert.Throws<FormatException>(action: () => ModuleId.Parse(value: ""));
    }

    /// <summary>Разбор отклоняет старые имена, лишние символы и другие форматы GUID.</summary>
    [Test]
    [Arguments(values: "home-pc")]
    [Arguments(values: "+19b4cf0-2a55-7000-8000-0123456789ab")]
    [Arguments(values: "0x9b4cf0-2a55-7000-8000-0123456789ab")]
    [Arguments(values: " " + TestNode.Id)]
    [Arguments(values: "{" + TestNode.Id + "}")]
    [Arguments(values: "019b4cf02a55700080000123456789ab")]
    [Arguments(values: "00000000-0000-0000-0000-000000000000")]
    public async Task NodeId_ShouldRejectInvalidText(string value)
    {
        bool valid = NodeId.TryParse(value: value, result: out NodeId? node);
        await Assert.That(value: valid).IsFalse();
        await Assert.That(value: node).IsNull();
        Assert.Throws<FormatException>(action: () => NodeId.Parse(value: value));
    }

    private static T Parse<T>(string value) where T : IParsable<T>
        => T.Parse(s: value, provider: null);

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
                public static NodeId Replace(NodeId nodeId) => nodeId with { Value = System.Guid.Empty };
            }
            """;

        string[] errors = ExternalCompilation.GetDiagnostics(source: Source)
            .Where(predicate: diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .Select(selector: diagnostic => diagnostic.Id)
            .ToArray();

        await Assert.That(value: errors).IsEquivalentTo(expected: ["CS1503", "CS0200"]);
    }
}
