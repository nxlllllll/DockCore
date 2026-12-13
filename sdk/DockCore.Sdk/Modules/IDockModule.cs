using DockCore.Sdk.Modules.Models;
using DockCore.Sdk.Modules.Results;
using DockCore.Sdk.Sdui.Models;

namespace DockCore.Sdk.Modules;

/// <summary>
/// Базовый контракт встроенного или внешнего плагина (модуля) DockCore.
/// Отвечает за рендеринг SDUI-экранов и выполнение команд на узле.
/// </summary>
public interface IDockModule : IAsyncDisposable
{
    /// <summary>Метаданные модуля для регистрации и проверки совместимости.</summary>
    ModuleManifest Manifest { get; }

    /// <summary>Инициализирует модуль данными узла перед первым использованием.</summary>
    ValueTask InitializeAsync(ModuleHostInfo host, CancellationToken cancellationToken);

    /// <summary>Строит SDUI-экран модуля для указанного маршрута.</summary>
    Task<SduiScreen> RenderAsync(ModuleRenderContext context, CancellationToken cancellationToken);

    /// <summary>Выполняет команду модуля и возвращает обновлённый экран или ошибку.</summary>
    Task<ModuleActionResult> ExecuteAsync(ModuleActionContext context, CancellationToken cancellationToken);
}
