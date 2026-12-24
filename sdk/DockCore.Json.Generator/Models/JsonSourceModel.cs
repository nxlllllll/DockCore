using Microsoft.CodeAnalysis;

namespace DockCore.Json.Generator.Models;

/// <summary>Область видимости фабрик объявленного partial-контракта.</summary>
internal sealed class JsonSourceModel(
    string imports,
    string? namespaceName,
    string className,
    Location location)
{
    internal string Imports { get; } = imports;
    internal string? NamespaceName { get; } = namespaceName;
    internal string ClassName { get; } = className;
    internal Location Location { get; } = location;
}
