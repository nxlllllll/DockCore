using DockCore.Shared.Authentication;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DockCore.Agent.Authentication;

/// <summary>Регистрация источника учётных данных и идентификатора узла.</summary>
internal static class NodeCredentialsServiceCollectionExtensions
{
    internal static IServiceCollection AddNodeCredentials(this IServiceCollection services)
    {
        services.TryAddSingleton<INodeTokenReader, NodeTokenV1Provider>();
        services.TryAddSingleton<INodeCredentialsProvider, ConfigurationNodeCredentialsProvider>();
        services.AddSingleton(implementationFactory: static provider =>
            provider.GetRequiredService<INodeCredentialsProvider>().NodeId
        );
        return services;
    }
}
