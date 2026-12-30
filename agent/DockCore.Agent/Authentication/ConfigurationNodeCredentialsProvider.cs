using DockCore.Agent.SignalR;
using DockCore.Sdk.Identifiers;
using DockCore.Shared.Authentication;

namespace DockCore.Agent.Authentication;

/// <summary>Загружает токен узла из конфигурации при запуске агента.</summary>
internal sealed class ConfigurationNodeCredentialsProvider : INodeCredentialsProvider
{
    private readonly NodeToken _token;

    /// <summary>Проверяет обязательный токен до инициализации модулей.</summary>
    public ConfigurationNodeCredentialsProvider(
        IConfiguration configuration,
        INodeTokenReader reader)
    {
        const string key = AgentHubOptions.SectionName + ":Token";
        if (!reader.TryParse(value: configuration[key], token: out NodeToken? token))
            throw new InvalidOperationException(message: $"Missing or invalid {key}.");

        _token = token;
    }

    /// <inheritdoc />
    public NodeId NodeId => _token.NodeId;

    /// <inheritdoc />
    public Task<string?> GetAccessTokenAsync()
        => Task.FromResult<string?>(result: _token.Reveal());
}
