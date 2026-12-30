namespace DockCore.ControlPlane.Api;

internal static class Program
{
    public static async Task Main(string[] args)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(args: args);
        WebApplication app = BuildApplication(builder: builder);
        await app.RunAsync();
    }

    internal static WebApplication BuildApplication(WebApplicationBuilder builder)
    {
        builder.AddControlPlane();
        WebApplication app = builder.Build();
        app.MapControlPlane();
        return app;
    }
}
