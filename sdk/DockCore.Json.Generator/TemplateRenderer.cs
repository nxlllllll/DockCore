using Scriban;
using Scriban.Runtime;

namespace DockCore.Json.Generator;

internal static class TemplateRenderer
{
    /// <summary>Генерирует исходный код по встроенному шаблону.</summary>
    public static string Render(string name, object model)
    {
        using Stream stream = typeof(TemplateRenderer).Assembly.GetManifestResourceStream(name: name)
            ?? throw new InvalidOperationException(message: $"Missing template '{name}'.");

        using StreamReader reader = new StreamReader(stream: stream);
        Template template = Template.Parse(text: reader.ReadToEnd(), sourceFilePath: name);
        if (template.HasErrors)
            throw new InvalidOperationException(message: String.Join(separator: "\n", values: template.Messages));

        ScriptObject globals = new ScriptObject(keyComparer: StringComparer.Ordinal);
        globals.Import(obj: model);

        TemplateContext context = new TemplateContext(keyComparer: StringComparer.Ordinal)
        {
            StrictVariables = true,
            EnableRelaxedMemberAccess = false,
        };
        context.PushGlobal(scriptObject: globals);
        return template.Render(context: context);
    }
}
