using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using DockCore.Sdk.Identifiers;

namespace DockCore.Shared.Authentication;

/// <summary>Выпускает и разбирает токены агентов версии v1.</summary>
public sealed class NodeTokenV1Provider : INodeTokenReader, INodeTokenIssuer
{
    /// <summary>Размер секрета в байтах.</summary>
    public const int SecretSize = 32;

    private const string Version = "v1";
    private const char Separator = '.';
    private static readonly SearchValues<char> HexDigits = SearchValues.Create(values: "0123456789abcdef");

    /// <inheritdoc />
    public NodeToken Generate()
        => Generate(nodeId: new NodeId(Value: Guid.CreateVersion7()));

    /// <inheritdoc />
    public NodeToken Generate(NodeId nodeId)
    {
        Span<byte> secret = stackalloc byte[SecretSize];
        try
        {
            RandomNumberGenerator.Fill(data: secret);
            return Create(nodeId: nodeId, secret: secret);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(buffer: secret);
        }
    }

    /// <summary>Собирает токен из идентификатора узла и готового секрета.</summary>
    public static NodeToken Create(NodeId nodeId, ReadOnlySpan<byte> secret)
    {
        ArgumentNullException.ThrowIfNull(argument: nodeId);
        if (secret.Length != SecretSize)
            throw new ArgumentException(message: $"Expected {SecretSize} secret bytes.", paramName: nameof(secret));

        string hex = Convert.ToHexStringLower(bytes: secret);
        string value = String.Join(separator: Separator, value: [Version, nodeId.ToString(), hex]);
        return new NodeToken(nodeId: nodeId, version: Version, value: value);
    }

    /// <summary>Проверяет формат токена без обращения к серверу.</summary>
    public bool TryParse(
        string? value,
        [NotNullWhen(returnValue: true)] out NodeToken? token)
    {
        token = null;
        if (value?.Split(separator: Separator, count: 4) is not [Version, { } id, { } secret])
            return false;

        if (!NodeId.TryParse(value: id, result: out NodeId? nodeId))
            return false;

        if (id.AsSpan().ContainsAnyInRange(lowInclusive: 'A', highInclusive: 'F'))
            return false;

        if (secret.Length != SecretSize * 2 || secret.AsSpan().ContainsAnyExcept(values: HexDigits))
            return false;

        token = new NodeToken(nodeId: nodeId, version: Version, value: value);
        return true;
    }
}
