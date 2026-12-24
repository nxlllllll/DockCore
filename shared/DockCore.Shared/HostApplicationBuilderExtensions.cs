using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ZLogger;
using ZLogger.Formatters;
using ZLogger.Providers;

namespace DockCore.Shared;

public static class HostApplicationBuilderExtensions
{
    extension<TBuilder>(TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        public TBuilder AddDockCoreDefaults()
        {
            builder.AddDockCoreLogging();
            builder.Services.AddDockCoreJsonContracts();
            builder.Services.AddSingleton(implementationInstance: TimeProvider.System);
            return builder;
        }

        public TBuilder AddDockCoreLogging()
        {
            builder.Logging.ClearProviders();
            builder.Logging.AddZLoggerConsole(configure: options =>
            {
                options.IncludeScopes = true;
                options.LogToStandardErrorThreshold = LogLevel.Error;

                if (builder.Environment.IsProduction())
                    options.UseJsonFormatter(configure: formatter => formatter.UseUtcTimestamp = true);
                else
                    options.UsePlainTextFormatter(configure: ConfigurePlainTextFormatter);
            });
            return builder;
        }
    }

    private static void ConfigurePlainTextFormatter(PlainTextZLoggerFormatter formatter)
    {
        formatter.SetPrefixFormatter(
            format: $"{0:utc-longdate} [{1:short}] ",
            formatter: (in template, in info) => template.Format(arg0: info.Timestamp, arg1: info.LogLevel)
        );
        formatter.SetSuffixFormatter(
            format: $" ({0})",
            formatter: (in template, in info) => template.Format(arg0: info.Category)
        );
    }
}
