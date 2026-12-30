using System.Net.Http.Headers;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;

namespace DockCore.ControlPlane.Api.Authentication;

/// <summary>Передаёт схеме единственный Bearer-токен из заголовка HTTPS-запроса.</summary>
internal abstract class BearerAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder
) : AuthenticationHandler<AuthenticationSchemeOptions>(
    options: options,
    logger: logger,
    encoder: encoder)
{
    private const string Bearer = "Bearer";

    /// <inheritdoc />
    protected sealed override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        StringValues authorization = Request.Headers.Authorization;
        if (authorization.Count is 0)
            return AuthenticateResult.NoResult();

        if (!Request.IsHttps)
            return AuthenticateResult.Fail(failureMessage: "Bearer authentication requires HTTPS.");

        if (authorization.Count != 1)
            return InvalidToken();

        if (!AuthenticationHeaderValue.TryParse(input: authorization[0], parsedValue: out var header))
            return InvalidToken();

        if (!header.Scheme.Equals(value: Bearer, comparisonType: StringComparison.OrdinalIgnoreCase))
            return AuthenticateResult.NoResult();

        if (String.IsNullOrWhiteSpace(value: header.Parameter))
            return InvalidToken();

        return await AuthenticateTokenAsync(value: header.Parameter, cancellationToken: Context.RequestAborted);
    }

    protected abstract Task<AuthenticateResult> AuthenticateTokenAsync(
        string value,
        CancellationToken cancellationToken
    );

    /// <inheritdoc />
    protected sealed override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.Headers.WWWAuthenticate = Bearer;
        await base.HandleChallengeAsync(properties: properties);
    }

    protected static AuthenticateResult InvalidToken()
        => AuthenticateResult.Fail(failureMessage: "Invalid bearer token.");
}
