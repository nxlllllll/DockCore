using System.Text.Json;
using DockCore.Sdk.Identifiers;
using DockCore.Shared.Authentication;
using DockCore.Tests.Fixtures.Common;

namespace DockCore.Tests.Shared.Authentication;

/// <summary>Проверяет выпуск токенов и разбор их открытой части агентом.</summary>
public sealed class NodeTokenTests
{
    private const string Secret = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    private const string Id = TestNode.Id;
    private const string Prefix = "v1." + Id + ".";
    private const string Token = Prefix + Secret;
    private static readonly NodeTokenV1Provider Provider = new NodeTokenV1Provider();

    /// <summary>Формат содержит версию, GUID в формате D и секрет в hex.</summary>
    [Test]
    public async Task Create_ShouldProduceCanonicalToken()
    {
        NodeId node = NodeId.Parse(value: Id);
        NodeToken token = NodeTokenV1Provider.Create(nodeId: node, secret: Convert.FromHexString(s: Secret));
        await Assert.That(value: token.Reveal()).IsEqualTo(expected: Token);
        await AssertParsedAsync(value: Token, expected: node);
    }

    /// <summary>Сервер назначает новым узлам разные UUIDv7.</summary>
    [Test]
    public async Task Generate_ShouldAssignNewIdentity()
    {
        NodeToken first = Provider.Generate();
        NodeToken second = Provider.Generate();

        await Assert.That(value: first.NodeId.Value.Version).IsEqualTo(expected: 7);
        await Assert.That(value: first.NodeId).IsNotEqualTo(notExpected: second.NodeId);
        await AssertParsedAsync(value: first.Reveal(), expected: first.NodeId);
    }

    /// <summary>Повторный выпуск меняет секрет и сохраняет идентификатор узла.</summary>
    [Test]
    public async Task Generate_ShouldPreserveNodeIdAndRotateSecret()
    {
        NodeId node = NodeId.Parse(value: Id);
        NodeToken first = Provider.Generate(nodeId: node);
        NodeToken second = Provider.Generate(nodeId: node);

        await AssertParsedAsync(value: first.Reveal(), expected: node);
        await AssertParsedAsync(value: second.Reveal(), expected: node);
        await Assert.That(value: first.Reveal()).IsNotEqualTo(notExpected: second.Reveal());
        await Assert.That(value: first.ToString()).IsNotEqualTo(notExpected: second.ToString());
    }

    /// <summary>Интерполяция и сериализация объекта не раскрывают секрет.</summary>
    [Test]
    public async Task Token_ShouldHideSecretByDefault()
    {
        NodeToken token = NodeTokenV1Provider.Create(
            nodeId: TestNode.Home,
            secret: Convert.FromHexString(s: Secret)
        );
        await Assert.That(value: $"{token}").IsEqualTo(expected: $"{Prefix}[REDACTED] #ae23e0a12fe2");
        await Assert.That(value: Provider.TryParse(value: Token, token: out NodeToken? parsed)).IsTrue();
        await Assert.That(value: parsed!.ToString()).IsEqualTo(expected: token.ToString());
        string json = JsonSerializer.Serialize(value: token);
        await Assert.That(value: json.Contains(value: Secret, comparisonType: StringComparison.Ordinal)).IsFalse();
    }

    /// <summary>Запрещает неверный размер секрета и отсутствие идентификатора.</summary>
    [Test]
    public void Create_ShouldRejectInvalidInput()
    {
        NodeId node = NodeId.Parse(value: Id);
        Assert.Throws<ArgumentException>(action: () => NodeTokenV1Provider.Create(nodeId: node, secret: new byte[31]));
        Assert.Throws<ArgumentException>(action: () => NodeTokenV1Provider.Create(nodeId: node, secret: new byte[33]));
        Assert.Throws<ArgumentNullException>(action: () => NodeTokenV1Provider.Create(
            nodeId: null!,
            secret: new byte[NodeTokenV1Provider.SecretSize]
        ));
    }

    /// <summary>Отклоняет неверную структуру, версию, кодировку идентификатора и формат секрета.</summary>
    [Test]
    [Arguments(values: null)]
    [Arguments(values: "")]
    [Arguments(values: Secret)]
    [Arguments(values: "v1.." + Secret)]
    [Arguments(values: "v2." + Id + "." + Secret)]
    [Arguments(values: "dc1." + Id + "." + Secret)]
    [Arguments(values: Token + ".extra")]
    [Arguments(values: "v1.SG9tZS0wMQ." + Secret)]
    [Arguments(values: "v1.00000000-0000-0000-0000-000000000000." + Secret)]
    [Arguments(values: "v1.019B4CF0-2A55-7000-8000-0123456789AB." + Secret)]
    [Arguments(values: "v1.019b4cf02a55700080000123456789ab." + Secret)]
    [Arguments(values: Prefix + "0123")]
    [Arguments(values: Token + "a")]
    [Arguments(values: Prefix + "ABCDEF0123456789abcdef0123456789abcdef0123456789abcdef0123456789")]
    [Arguments(values: Prefix + "zbcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789")]
    public async Task TryParse_ShouldRejectInvalidToken(string? value)
    {
        bool valid = Provider.TryParse(value: value, token: out NodeToken? token);
        await Assert.That(value: valid).IsFalse();
        await Assert.That(value: token).IsNull();
    }

    private static async Task AssertParsedAsync(string value, NodeId expected)
    {
        bool valid = Provider.TryParse(value: value, token: out NodeToken? token);
        await Assert.That(value: valid).IsTrue();
        await Assert.That(value: token!.NodeId).IsEqualTo(expected: expected);
        await Assert.That(value: token.Reveal()).IsEqualTo(expected: value);
    }
}
