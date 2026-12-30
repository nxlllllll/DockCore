using System.Security.Claims;
using System.Text.Encodings.Web;
using DockCore.Sdk.Identifiers;
using DockCore.Shared.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace DockCore.ControlPlane.Api.Authentication;

/// <summary>Проверяет токен агента и привязывает подключение к узлу.</summary>
internal sealed class NodeAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    INodeTokenReader reader,
    INodeTokenStore tokenStore
) : BearerAuthenticationHandler(
    options: options,
    logger: logger,
    encoder: encoder)
{
    /// <inheritdoc />
    protected override async Task<AuthenticateResult> AuthenticateTokenAsync(
        string value,
        CancellationToken cancellationToken)
    {
        if (!reader.TryParse(value: value, token: out NodeToken? token))
            return InvalidToken();

        NodeId? nodeId = await tokenStore.ResolveAsync(
            tokenHash: token.ComputeHash(),
            cancellationToken: cancellationToken
        );

        if (nodeId != token.NodeId)
            return InvalidToken();

        return AuthenticateResult.Success(ticket: CreateTicket(nodeId: nodeId));
    }

    private AuthenticationTicket CreateTicket(NodeId nodeId)
    {
        Claim identifier = new Claim(
            type: ClaimTypes.NameIdentifier,
            value: nodeId.ToString()
        );
        ClaimsIdentity identity = new ClaimsIdentity(
            claims: [identifier],
            authenticationType: Scheme.Name
        );
        return new AuthenticationTicket(
            principal: new ClaimsPrincipal(identity: identity),
            authenticationScheme: Scheme.Name
        );
    }
}
