using DockCore.Shared.Authentication;
using Microsoft.AspNetCore.Authentication;

namespace DockCore.ControlPlane.Api.Authentication;

/// <summary>Подключает аутентификацию агентов по токенам узлов.</summary>
internal static class NodeAuthenticationExtensions
{
    /// <summary>Регистрирует хранилище, схему проверки и политику доступа агента.</summary>
    public static IServiceCollection AddNodeAuthentication(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        NodeTokenV1Provider tokens = new NodeTokenV1Provider();
        services.AddSingleton<INodeTokenIssuer>(implementationInstance: tokens);
        services.AddSingleton<INodeTokenReader>(implementationInstance: tokens);
        services.AddSingleton<INodeTokenStore>(
            implementationInstance: new ConfigurationNodeTokenStore(configuration: configuration)
        );
        services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, NodeAuthenticationHandler>(
            authenticationScheme: NodeAuthenticationDefaults.Scheme,
            configureOptions: null
        );
        services.AddAuthorizationBuilder().AddPolicy(
            name: NodeAuthenticationDefaults.Policy,
            configurePolicy: static policy => policy
                .AddAuthenticationSchemes(schemes: [NodeAuthenticationDefaults.Scheme])
                .RequireAuthenticatedUser()
        );
        return services;
    }
}
