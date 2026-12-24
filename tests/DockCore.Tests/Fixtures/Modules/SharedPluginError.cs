using DockCore.Sdk.Errors;
using DockCore.Sdk.Modules.Errors;

namespace DockCore.Tests.Fixtures.Modules;

/// <summary>Одна модель ошибки, для которой разные сборки могут объявить собственный контракт.</summary>
[ErrorCode(code: "shared")]
public sealed record SharedPluginError(int Value) : ModuleError;
