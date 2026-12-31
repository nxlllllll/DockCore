using System.Text.Json;

namespace DockCore.Tests.Fixtures.Json;

/// <summary>Переименовывает одно свойство и считает обращения к нему.</summary>
internal sealed class RecordingNamingPolicy(string property, string replacement) : JsonNamingPolicy
{
    internal int Calls { get; private set; }

    /// <inheritdoc />
    public override string ConvertName(string name)
    {
        if (!String.Equals(a: name, b: property, comparisonType: StringComparison.Ordinal))
            return CamelCase.ConvertName(name: name);

        Calls++;
        return replacement;
    }
}
