using System.Collections.Frozen;
using System.Security.Cryptography;
using DockCore.Sdk.Identifiers;

namespace DockCore.ControlPlane.Api.Authentication;

/// <summary>Загружает привязки токенов к узлам при запуске Control Plane.</summary>
internal sealed class ConfigurationNodeTokenStore : INodeTokenStore
{
    private readonly FrozenDictionary<string, NodeId> _nodes;

    /// <summary>Проверяет записи и строит индекс по SHA-256 токенов.</summary>
    public ConfigurationNodeTokenStore(IConfiguration configuration)
    {
        Dictionary<string, NodeId> nodes = new Dictionary<string, NodeId>(comparer: StringComparer.OrdinalIgnoreCase);
        foreach (IConfigurationSection entry in configuration.GetSection(key: "NodeAuthentication:Nodes").GetChildren())
        {
            if (!NodeId.TryParse(value: entry["NodeId"], result: out NodeId? nodeId))
                throw new InvalidOperationException(message: $"Invalid NodeId at {entry.Path}.");

            string? hash = entry["TokenHash"];
            if (hash?.Length != SHA256.HashSizeInBytes * 2 || !hash.All(predicate: Char.IsAsciiHexDigit))
                throw new InvalidOperationException(message: $"Invalid TokenHash at {entry.Path}.");

            if (!nodes.TryAdd(key: hash, value: nodeId))
                throw new InvalidOperationException(message: $"Duplicate TokenHash at {entry.Path}.");
        }

        _nodes = nodes.ToFrozenDictionary(comparer: nodes.Comparer);
    }

    /// <inheritdoc />
    public ValueTask<NodeId?> ResolveAsync(
        string tokenHash,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(result: _nodes.GetValueOrDefault(key: tokenHash));
    }
}
