using DockCore.Sdk.Modules.Results;

namespace DockCore.Tests.Fixtures.Json;

/// <summary>Проверяет внешнюю обёртку результата без зависимости от реализации транспорта.</summary>
public sealed record JsonResponse(ModuleActionResult Result);
