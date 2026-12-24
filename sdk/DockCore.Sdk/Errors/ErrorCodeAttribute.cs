using System.Reflection;

namespace DockCore.Sdk.Errors;

/// <summary>Задаёт стабильный код ошибки для обмена между компонентами.</summary>
[AttributeUsage(validOn: AttributeTargets.Class)]
public sealed partial class ErrorCodeAttribute : Attribute
{
    /// <summary>Создаёт атрибут с непустым кодом ошибки.</summary>
    public ErrorCodeAttribute(string code)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(argument: code);
        Code = code;
    }

    /// <summary>Код ошибки в JSON.</summary>
    public string Code { get; }

    private static partial string? GetBuiltInCode(Type type);

    // У плагина может быть собственный код даже при наследовании от встроенной ошибки.
    internal static string GetCode(Type type)
        => GetBuiltInCode(type: type)
            ?? type.GetCustomAttribute<ErrorCodeAttribute>(inherit: true)?.Code
            ?? throw new InvalidOperationException(message: $"Missing [ErrorCode] on '{type.FullName}'.");
}
