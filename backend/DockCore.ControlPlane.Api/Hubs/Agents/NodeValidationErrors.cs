using DockCore.Shared.Validation;

namespace DockCore.ControlPlane.Api.Hubs.Agents;

/// <summary>Публичные ошибки проверки регистрации узла.</summary>
internal static class NodeValidationErrors
{
    /// <summary>Узел указал неизвестную платформу или несколько платформ одновременно.</summary>
    public static ValidationError InvalidPlatform { get; } = new ValidationError(
        Code: "invalid_platform",
        Message: "Invalid node platform.",
        PropertyName: "node.platform"
    );

    /// <summary>Идентификаторы модулей на узле должны быть уникальными.</summary>
    public static ValidationError DuplicateModuleId { get; } = new ValidationError(
        Code: "duplicate_module_id",
        Message: "Duplicate module ID.",
        PropertyName: "modules"
    );
}
