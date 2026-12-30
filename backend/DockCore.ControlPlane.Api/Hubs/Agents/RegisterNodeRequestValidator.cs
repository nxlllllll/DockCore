using DockCore.Sdk;
using DockCore.Sdk.Identifiers;
using DockCore.Sdk.Modules.Enums;
using DockCore.Shared.Transport;
using DockCore.Shared.Validation;

namespace DockCore.ControlPlane.Api.Hubs.Agents;

/// <summary>Проверяет платформу узла и уникальность идентификаторов его модулей.</summary>
internal sealed class RegisterNodeRequestValidator : Validator<RegisterNodeRequest>
{
    /// <inheritdoc />
    protected override void Validate(RegisterNodeRequest request, ValidationContext context)
    {
        ModulePlatforms platform = request.Node.Platform;
        if (!Enum.IsDefined(value: platform) || platform.IsMultiFlag())
            context.AddError(error: NodeValidationErrors.InvalidPlatform);

        if (HasDuplicateModules(modules: request.Modules))
            context.AddError(error: NodeValidationErrors.DuplicateModuleId);
    }

    private static bool HasDuplicateModules(IReadOnlyList<ModuleInfo> modules)
    {
        HashSet<ModuleId> ids = [];
        foreach (ModuleInfo module in modules)
        {
            if (!ids.Add(item: module.Manifest.Id))
                return true;
        }

        return false;
    }
}
