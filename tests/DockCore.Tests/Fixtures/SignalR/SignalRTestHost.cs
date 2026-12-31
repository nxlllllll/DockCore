using System.Security.Cryptography;
using System.Text;
using DockCore.Tests.Fixtures.Common;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace DockCore.Tests.Fixtures.SignalR;

/// <summary>Задаёт изолированные настройки HTTPS и токена для обоих серверов SignalR.</summary>
internal static class SignalRTestHost
{
    internal const string Address = "https://127.0.0.1:0";

    internal static WebApplicationBuilder CreateBuilder(
        AgentHubCertificate tls,
        string address = Address,
        string acceptedToken = TestNode.Token)
    {
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection();
        builder.Logging.SetMinimumLevel(level: LogLevel.None);
        builder.WebHost.UseKestrelHttpsConfiguration().UseUrls(urls: [address]);
        builder.WebHost.ConfigureKestrel(options: options => options.ConfigureHttpsDefaults(
            configureOptions: https => https.ServerCertificate = tls.Certificate));
        builder.Configuration["NodeAuthentication:Nodes:0:NodeId"] = TestNode.Id;
        byte[] hash = SHA256.HashData(source: Encoding.UTF8.GetBytes(s: acceptedToken));
        builder.Configuration["NodeAuthentication:Nodes:0:TokenHash"] = Convert.ToHexString(bytes: hash);
        return builder;
    }
}
