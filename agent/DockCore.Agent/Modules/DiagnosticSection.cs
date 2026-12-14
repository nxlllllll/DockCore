using DockCore.Sdk.Sdui.Nodes;

namespace DockCore.Agent.Modules;

/// <summary>Собирает карточку диагностики и соответствующий раздел отчёта для поддержки.</summary>
internal sealed class DiagnosticSection(string title)
{
    private readonly List<KeyValueNode> _fields = [];
    private readonly List<string> _reportLines = [title];

    internal void AddField(string label, string value, string? reportValue = null)
    {
        AddScreenField(label: label, value: value);
        _reportLines.Add(item: $"{label} = {reportValue ?? value}");
    }

    internal void AddScreenField(
        string label,
        string value,
        bool copyable = false
    ) => _fields.Add(item: new KeyValueNode { Label = label, Value = value, Copyable = copyable });

    internal CardNode BuildCard()
        => new CardNode { Title = title, Children = _fields };

    internal string FormatReport()
        => String.Join(separator: '\n', values: _reportLines);
}
