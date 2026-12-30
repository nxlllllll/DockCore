using System.Text.Json;
using DockCore.Generated;
using DockCore.Sdk.Serialization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace DockCore.Shared;

/// <summary>Подключает JSON-контракты SDK и транспорта к приложению.</summary>
public static class DockCoreJsonExtensions
{
    /// <summary>Настраивает сериализатор и добавляет недостающие конвертеры обеих сборок.</summary>
    public static JsonSerializerOptions AddDockCoreJsonContracts(this JsonSerializerOptions options)
    {
        DockCoreJsonConfigurator.Configure(options: options);
        JsonContractRegistry.Register(options: options);

        return options;
    }

    /// <summary>Регистрирует общие настройки JSON для внедрения в сервисы приложения.</summary>
    public static IServiceCollection AddDockCoreJsonContracts(this IServiceCollection services)
    {
        services.Configure<JsonSerializerOptions>(
            configureOptions: static options => options.AddDockCoreJsonContracts()
        );
        services.TryAddSingleton<JsonSerializerOptions>(
            implementationFactory: static provider =>
                provider.GetRequiredService<IOptions<JsonSerializerOptions>>().Value
        );
        return services;
    }
}
