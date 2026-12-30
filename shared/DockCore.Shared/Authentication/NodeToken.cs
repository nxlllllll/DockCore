using System.Security.Cryptography;
using System.Text;
using DockCore.Sdk.Identifiers;

namespace DockCore.Shared.Authentication;

/// <summary>Токен агента с открытым идентификатором узла. Подлинность проверяет Control Plane.</summary>
public sealed class NodeToken
{
    private readonly string _value;
    private readonly string _version;

    internal NodeToken(NodeId nodeId, string version, string value)
    {
        NodeId = nodeId;
        _version = version;
        _value = value;
    }

    /// <summary>Идентификатор узла из токена.</summary>
    public NodeId NodeId { get; }

    /// <summary>Возвращает полный токен для отправки или вычисления хеша.</summary>
    public string Reveal() => _value;

    /// <summary>Возвращает SHA-256 полной строки токена для поиска в хранилище.</summary>
    public string ComputeHash()
        => Convert.ToHexStringLower(bytes: SHA256.HashData(source: Encoding.UTF8.GetBytes(s: _value)));

    /// <summary>Для журнала оставляет версию, идентификатор и короткий отпечаток.</summary>
    public override string ToString() => $"{_version}.{NodeId}.[REDACTED] #{ComputeHash()[..12]}";
}
