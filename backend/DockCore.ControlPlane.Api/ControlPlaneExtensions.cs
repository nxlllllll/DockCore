using DockCore.ControlPlane.Api.Authentication;
using DockCore.ControlPlane.Api.Hubs;
using DockCore.ControlPlane.Api.Hubs.Agents;
using DockCore.ControlPlane.Api.Hubs.Agents.Pipeline;
using DockCore.ControlPlane.Api.Nodes;
using DockCore.Generated;
using DockCore.Sdk;
using DockCore.Shared;
using Microsoft.AspNetCore.SignalR;

namespace DockCore.ControlPlane.Api;

/// <summary>Регистрация сервисов и маршрутов Control Plane.</summary>
internal static class ControlPlaneExtensions
{
    /// <summary>Подключает сервисы Control Plane и общие настройки DockCore.</summary>
    public static void AddControlPlane(this IHostApplicationBuilder builder)
    {
        builder.AddDockCoreDefaults();
        builder.Services.AddNodeAuthentication(configuration: builder.Configuration);
        builder.Services.AddSingleton<INodeRegistry, NodeRegistry>();
        builder.Services.AddSingleton<RegisteredNodeFactory>();
        builder.Services.AddControlPlaneHubs();
        builder.Services.ConfigureHttpJsonOptions(
            configureOptions: static options => options.SerializerOptions.AddDockCoreJsonContracts()
        );
    }

    /// <summary>Публикует хаб агентов и маршрут проверки состояния API.</summary>
    public static void MapControlPlane(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapHub<AgentHub>(pattern: "/hubs/agent");
        endpoints.MapGet(pattern: "/health", handler: (TimeProvider timeProvider) => Results.Ok(value: new
        {
            status = "ok",
            contractVersion = SduiContract.Version,
            timestampUtc = timeProvider.GetUtcNow(),
        }));
    }

    private static void AddControlPlaneHubs(this IServiceCollection services)
    {
        services.AddOptions<AgentClientOptions>()
            .BindConfiguration(configSectionPath: AgentClientOptions.SectionName)
            .Validate(
                validation: static options => options.RequestTimeout.TotalMilliseconds is >= 1 and < UInt32.MaxValue,
                failureMessage: "AgentClient:RequestTimeout must be a positive timer interval of at least 1 ms."
            )
            .ValidateOnStart();
        services.AddAgentPipeline();
        services.AddSingleton<IAgentClient, AgentClient>();
        services.AddGeneratedValidators();
        services.AddSignalR(configure: static options => options.AddFilter<ValidationHubFilter>())
            .AddJsonProtocol(configure: static options => options.PayloadSerializerOptions.AddDockCoreJsonContracts());
    }
}
