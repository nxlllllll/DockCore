using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using DockCore.Agent.Authentication;
using DockCore.ControlPlane.Api.Authentication;
using DockCore.Shared.Authentication;
using DockCore.Tests.Fixtures.Common;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DockCore.Tests.Api.Authentication;

/// <summary>Проверяет привязку токена агента к идентификатору, назначенному Control Plane.</summary>
public sealed class NodeAuthenticationTests
{
    private const string Secret = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    private const string NodeId = TestNode.Id;
    private const string OtherId = TestNode.OtherId;
    private const string Token = "v1." + NodeId + "." + Secret;
    private const string OtherToken = "v1." + OtherId + "." +
        "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string First = "NodeAuthentication:Nodes:0";
    private const string Second = "NodeAuthentication:Nodes:1";

    /// <summary>Политика агента берёт NodeId из хранилища и не доверяет данным запроса.</summary>
    [Test]
    public async Task AgentPolicy_ShouldIdentifyNodeByItsToken()
    {
        using ConfigurationManager configuration = CreateConfiguration();
        using ServiceProvider services = CreateServices(configuration: configuration);
        using IServiceScope scope = services.CreateScope();
        DefaultHttpContext context = CreateContext(scope: scope);
        context.Request.Headers.Authorization = $"bearer {Token}";
        context.Request.QueryString = new QueryString(value: "?nodeId=other");

        PolicyAuthorizationResult access = await AuthorizeAgentAsync(context: context);

        await Assert.That(value: access.Succeeded).IsTrue();
        await Assert.That(value: context.User.Identity!.AuthenticationType)
            .IsEqualTo(expected: NodeAuthenticationDefaults.Scheme);
        Claim identity = context.User.Claims.Single();
        await Assert.That(value: identity.Type).IsEqualTo(expected: ClaimTypes.NameIdentifier);
        await Assert.That(value: identity.Value).IsEqualTo(expected: NodeId);
    }

    /// <summary>Сервер и агент получают один ID из выданного токена, включая замену секрета.</summary>
    [Test]
    public async Task RotateToken_ShouldPreserveIdentityAndRejectPreviousToken()
    {
        using ConfigurationManager initial = new ConfigurationManager();
        using ServiceProvider issuer = CreateServices(configuration: initial);
        INodeTokenIssuer generator = issuer.GetRequiredService<INodeTokenIssuer>();
        NodeToken original = generator.Generate();
        NodeToken current = generator.Generate(nodeId: original.NodeId);

        using ConfigurationManager agent = new ConfigurationManager { ["AgentHub:Token"] = current.Reveal() };
        ConfigurationNodeCredentialsProvider loaded = new ConfigurationNodeCredentialsProvider(
            configuration: agent,
            reader: new NodeTokenV1Provider()
        );
        await Assert.That(value: loaded.NodeId).IsEqualTo(expected: original.NodeId);

        using ConfigurationManager server = new ConfigurationManager
        {
            [$"{First}:NodeId"] = original.NodeId.ToString(),
            [$"{First}:TokenHash"] = current.ComputeHash(),
        };
        using ServiceProvider services = CreateServices(configuration: server);
        await AssertRejectedAsync(services: services, authorization: $"Bearer {original.Reveal()}");

        using IServiceScope scope = services.CreateScope();
        DefaultHttpContext context = CreateContext(scope: scope);
        context.Request.Headers.Authorization = $"Bearer {await loaded.GetAccessTokenAsync()}";
        PolicyAuthorizationResult access = await AuthorizeAgentAsync(context: context);

        await Assert.That(value: access.Succeeded).IsTrue();
        await Assert.That(value: context.User.Claims.Single().Value).IsEqualTo(expected: loaded.NodeId.ToString());
    }

    /// <summary>Два подключения получают идентификаторы своих узлов независимо друг от друга.</summary>
    [Test]
    public async Task Authenticate_ShouldSeparateNodes()
    {
        using ConfigurationManager configuration = CreateConfiguration();
        configuration[$"{Second}:NodeId"] = OtherId;
        configuration[$"{Second}:TokenHash"] = Hash(token: OtherToken);
        using ServiceProvider services = CreateServices(configuration: configuration);

        using IServiceScope first = services.CreateScope();
        using IServiceScope second = services.CreateScope();
        DefaultHttpContext home = CreateContext(scope: first);
        DefaultHttpContext other = CreateContext(scope: second);
        home.Request.Headers.Authorization = $"Bearer {Token}";
        other.Request.Headers.Authorization = $"Bearer {OtherToken}";

        AuthenticateResult homeResult = await home.AuthenticateAsync(scheme: NodeAuthenticationDefaults.Scheme);
        AuthenticateResult otherResult = await other.AuthenticateAsync(scheme: NodeAuthenticationDefaults.Scheme);

        await Assert.That(value: homeResult.Principal!.Claims.Single().Value).IsEqualTo(expected: NodeId);
        await Assert.That(value: otherResult.Principal!.Claims.Single().Value).IsEqualTo(expected: OtherId);
    }

    /// <summary>Отклоняет неверные данные, токен в URL и передачу секрета по HTTP.</summary>
    [Test]
    public async Task Authenticate_ShouldRejectInvalidCredentials()
    {
        using ConfigurationManager configuration = CreateConfiguration();
        using ServiceProvider services = CreateServices(configuration: configuration);

        await AssertRejectedAsync(services: services, authorization: null);
        await AssertRejectedAsync(services: services, authorization: "Bearer");
        await AssertRejectedAsync(services: services, authorization: $"Basic {Token}");
        await AssertRejectedAsync(services: services, authorization: $"Bearer {OtherToken}");
        await AssertRejectedAsync(services: services, authorization: $"Bearer {Token.ToUpperInvariant()}");
        await AssertRejectedAsync(services: services, authorization: $"Bearer {Hash(token: Token)}");
        await AssertRejectedAsync(services: services, authorization: $"Bearer {Token}", scheme: "http");
        await AssertRejectedAsync(services: services, authorization: $"Bearer {Token}", duplicate: true);
    }

    /// <summary>Схема пропускает запросы без Bearer и отклоняет повреждённые токены.</summary>
    [Test]
    [Arguments(values: [null, true])]
    [Arguments(values: ["Basic credentials", true])]
    [Arguments(values: ["Bearer", false])]
    [Arguments(values: ["Bearer invalid", false])]
    public async Task Authenticate_ShouldDistinguishMissingAndInvalidTokens(string? header, bool missing)
    {
        using ConfigurationManager configuration = CreateConfiguration();
        using ServiceProvider services = CreateServices(configuration: configuration);
        using IServiceScope scope = services.CreateScope();
        DefaultHttpContext context = CreateContext(scope: scope);
        context.Request.Headers.Authorization = header;

        AuthenticateResult result = await context.AuthenticateAsync(scheme: NodeAuthenticationDefaults.Scheme);

        await Assert.That(value: result.None).IsEqualTo(expected: missing);
        await Assert.That(value: result.Failure is not null).IsEqualTo(expected: !missing);
        await Assert.That(value: result.Principal).IsNull();
    }

    /// <summary>Без настроенных узлов доступ закрыт.</summary>
    [Test]
    public async Task Authenticate_ShouldDenyAccessByDefault()
    {
        using ConfigurationManager configuration = new ConfigurationManager();
        using ServiceProvider services = CreateServices(configuration: configuration);
        await AssertRejectedAsync(services: services, authorization: $"Bearer {Token}");
    }

    /// <summary>Отклоняет подмену частей токена и старый формат с известным хешем.</summary>
    [Test]
    public async Task Authenticate_ShouldRejectTamperingAndLegacySecrets()
    {
        using ConfigurationManager configuration = CreateConfiguration();
        configuration[$"{Second}:NodeId"] = NodeId;
        configuration[$"{Second}:TokenHash"] = Hash(token: Secret);
        using ServiceProvider services = CreateServices(configuration: configuration);

        await AssertRejectedAsync(services: services, authorization: $"Bearer v2.{NodeId}.{Secret}");
        await AssertRejectedAsync(services: services, authorization: $"Bearer v1.X.{Secret}");
        await AssertRejectedAsync(services: services, authorization: $"Bearer v1.{OtherId}.{Secret}");
        await AssertRejectedAsync(services: services, authorization: $"Bearer {Token[..^1]}0");
        await AssertRejectedAsync(services: services, authorization: $"Bearer {Secret}");
    }

    /// <summary>Отклоняет совпавший хеш, привязанный к другому узлу.</summary>
    [Test]
    public async Task Authenticate_ShouldRejectMismatchedNodeId()
    {
        using ConfigurationManager configuration = CreateConfiguration();
        configuration[$"{First}:NodeId"] = OtherId;
        using ServiceProvider services = CreateServices(configuration: configuration);

        await AssertRejectedAsync(services: services, authorization: $"Bearer {Token}");
    }

    /// <summary>Неполные, повреждённые или неоднозначные привязки мешают запуску.</summary>
    [Test]
    public void AddNodeAuthentication_ShouldRejectInvalidConfiguration()
    {
        using ConfigurationManager configuration = CreateConfiguration();
        configuration[$"{Second}:NodeId"] = OtherId;
        Assert.Throws<InvalidOperationException>(action: () => CreateServices(configuration: configuration));

        configuration[$"{Second}:TokenHash"] = new string(c: 'g', count: 64);
        Assert.Throws<InvalidOperationException>(action: () => CreateServices(configuration: configuration));

        configuration[$"{Second}:TokenHash"] = Hash(token: Token);
        Assert.Throws<InvalidOperationException>(action: () => CreateServices(configuration: configuration));

        configuration[$"{Second}:TokenHash"] = Hash(token: OtherToken);
        configuration[$"{Second}:NodeId"] = "home-pc";
        Assert.Throws<InvalidOperationException>(action: () => CreateServices(configuration: configuration));

        configuration[$"{Second}:NodeId"] = Guid.Empty.ToString();
        Assert.Throws<InvalidOperationException>(action: () => CreateServices(configuration: configuration));

        configuration[$"{Second}:NodeId"] = " ";
        Assert.Throws<InvalidOperationException>(action: () => CreateServices(configuration: configuration));
    }

    private static async Task AssertRejectedAsync(
        ServiceProvider services,
        string? authorization,
        string scheme = "https",
        bool duplicate = false)
    {
        using IServiceScope scope = services.CreateScope();
        DefaultHttpContext context = CreateContext(scope: scope);
        context.Request.Scheme = scheme;
        context.Request.QueryString = new QueryString(value: $"?access_token={Token}");
        context.Request.Headers.Authorization = authorization;
        if (duplicate)
            context.Request.Headers.Append(key: "Authorization", value: $"Bearer {Token}");

        PolicyAuthorizationResult result = await AuthorizeAgentAsync(context: context);
        await Assert.That(value: result.Challenged).IsTrue();
        await Assert.That(value: context.User.Claims).IsEmpty();

        await context.ChallengeAsync(scheme: NodeAuthenticationDefaults.Scheme);
        await Assert.That(value: context.Response.StatusCode).IsEqualTo(expected: StatusCodes.Status401Unauthorized);
        await Assert.That(value: context.Response.Headers.WWWAuthenticate.ToString()).IsEqualTo(expected: "Bearer");
    }

    private static async Task<PolicyAuthorizationResult> AuthorizeAgentAsync(HttpContext context)
    {
        IAuthorizationPolicyProvider policies = context.RequestServices
            .GetRequiredService<IAuthorizationPolicyProvider>();
        AuthorizationPolicy policy = await policies.GetPolicyAsync(policyName: NodeAuthenticationDefaults.Policy)
            ?? throw new InvalidOperationException(message: "Missing agent policy.");
        IPolicyEvaluator evaluator = context.RequestServices.GetRequiredService<IPolicyEvaluator>();
        AuthenticateResult result = await evaluator.AuthenticateAsync(policy: policy, context: context);
        return await evaluator.AuthorizeAsync(
            policy: policy,
            authenticationResult: result,
            context: context,
            resource: null
        );
    }

    private static DefaultHttpContext CreateContext(IServiceScope scope)
        => new DefaultHttpContext
        {
            RequestServices = scope.ServiceProvider,
            Request = { Scheme = "https" },
        };

    private static ServiceProvider CreateServices(IConfiguration configuration)
    {
        ServiceCollection services = new ServiceCollection();
        services.AddLogging();
        services.AddNodeAuthentication(configuration: configuration);
        return services.BuildServiceProvider();
    }

    private static ConfigurationManager CreateConfiguration()
        => new ConfigurationManager
        {
            [$"{First}:NodeId"] = NodeId,
            [$"{First}:TokenHash"] = Hash(token: Token).ToUpperInvariant(),
        };

    private static string Hash(string token)
        => Convert.ToHexStringLower(bytes: SHA256.HashData(source: Encoding.UTF8.GetBytes(s: token)));
}
