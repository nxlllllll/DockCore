using DockCore.Sdk;
using DockCore.Shared;

namespace DockCore.ControlPlane.Api;

internal static class Program
{
    public static async Task Main(string[] args)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(args: args);
        builder.AddDockCoreDefaults();
        builder.Services.ConfigureHttpJsonOptions(
            configureOptions: static options => options.SerializerOptions.AddDockCoreJsonContracts()
        );

        WebApplication app = builder.Build();

        app.MapGet(pattern: "/health", handler: (TimeProvider timeProvider) => Results.Ok(value: new
        {
            status = "ok",
            contractVersion = SduiContract.Version,
            timestampUtc = timeProvider.GetUtcNow(),
        }));

        await app.RunAsync();
    }
}
