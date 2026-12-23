using System.Text;
using System.Text.Encodings.Web;
using MyERP.DocGen.Schema;
using MyERP.DocGen.Sources;

namespace MyERP.DocGen.Generation;

public sealed record PrototypePage(string InterfaceKey, string FileName);

/// <summary>
/// Standalone SRS 4.5 wireframes. The ordered SRS 4.4 interface list is the sole source.
/// Every interface gets a wireframe, whether or not it is implemented; real screenshots belong to SDS 4.2 only (ADR-295).
/// </summary>
public static class PrototypePages
{
    private static readonly UTF8Encoding Utf8 = new(false);

    public static IReadOnlyList<PrototypePage> Generate(RequirementSet requirements, string directory, DatabaseSchema? schema = null,
        Func<string, ScreenLayout?>? screenOf = null, IReadOnlySet<string>? planned = null)
    {
        ArgumentNullException.ThrowIfNull(requirements);
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        Directory.CreateDirectory(directory);
        var pages = new List<PrototypePage>();
        var entries = new List<(InterfaceDefinition Definition, string FileName)>();
        foreach (var definition in requirements.OrderedInterfaces)
        {
            var fileName = $"4.5.1.{definition.Module}.{definition.Number}.html";
            var items = requirements.ItemsOf(definition).ToList();
            var data = WireframeDataResolver.Resolve(definition, requirements, schema);
            File.WriteAllText(Path.Combine(directory, fileName), RenderPage(definition, items, data, screenOf?.Invoke(definition.Key), planned: false), Utf8);
            pages.Add(new PrototypePage(definition.Key, fileName));
            if (planned?.Contains(definition.Key) == true)
            {
                // SDS 4.2 shows its own marked image, never the SRS 4.5 one.
                var plannedName = $"4.2.1.{definition.Key}.html";
                File.WriteAllText(Path.Combine(directory, plannedName), RenderPage(definition, items, data, null, planned: true), Utf8);
                pages.Add(new PrototypePage(definition.Key, plannedName));
            }

            entries.Add((definition, fileName));
        }

        var currentFiles = pages.Select(page => page.FileName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var oldFile in Directory.EnumerateFiles(directory, "4.*.html"))
        {
            if (!currentFiles.Contains(Path.GetFileName(oldFile))) File.Delete(oldFile);
        }
        var currentScreenshots = pages.Select(page => Path.ChangeExtension(page.FileName, ".png"))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var oldFile in Directory.EnumerateFiles(directory, "4.*.png"))
        {
            if (!currentScreenshots.Contains(Path.GetFileName(oldFile))) File.Delete(oldFile);
        }

        File.WriteAllText(Path.Combine(directory, "index.html"), RenderIndex(entries), Utf8);
        return pages;
    }

    private static string RenderPage(InterfaceDefinition definition, IReadOnlyList<InterfaceItem> items, WireframeData data, ScreenLayout? screen, bool planned)
    {
        var html = new StringBuilder();
        html.Append("<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><title>")
            .Append(E($"4.5.1.{definition.Key} {definition.Name}")).Append("</title><style>").Append(WireframeLayout.Css).Append(screen is null ? string.Empty : WireframeScreen.Css).Append("</style></head><body>");
        WireframeLayout.Render(html, definition, items, data, screen, planned);
        html.Append("</body></html>");
        return html.ToString();
    }

    private static string RenderIndex(IEnumerable<(InterfaceDefinition Definition, string FileName)> entries)
    {
        var html = new StringBuilder();
        Start(html, "SRS 4.5 User Interface Prototypes");
        html.Append("<a class=\"skip\" href=\"#main\">Skip to content</a><main id=\"main\" class=\"page\"><p class=\"eyebrow\">SRS 4.5 · User Portal</p><h1>Interface Prototypes</h1>")
            .Append("<p class=\"note\">The list follows the SRS 4.4 interface sequence. Every page is a requirement-stage wireframe; the implemented screens are shown in SDS 4.2.</p><nav aria-label=\"Interface prototypes\"><ol>");
        foreach (var (definition, fileName) in entries)
        {
            html.Append("<li><a href=\"").Append(E(fileName)).Append("\">4.5.1.").Append(E(definition.Key)).Append(' ').Append(E(definition.Name)).Append("</a></li>");
        }
        html.Append("</ol></nav></main></body></html>");
        return html.ToString();
    }

    private static void Start(StringBuilder html, string title)
    {
        html.Append("<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><title>")
            .Append(E(title)).Append("</title><style>")
            .Append("*{box-sizing:border-box}html{scroll-behavior:smooth}body{margin:0;background:#f4f7fb;color:#202b3a;font:16px/1.5 Arial,sans-serif}.page{max-width:1060px;margin:48px auto;padding:0 32px;overflow-wrap:anywhere}.skip{position:absolute;left:-10000px;top:8px;background:#fff;padding:8px}.skip:focus{left:8px;z-index:1}.eyebrow{color:#315a85;font-weight:700;letter-spacing:.05em}h1{font-size:32px;margin:8px 0 12px;text-wrap:balance}.note{color:#526176;margin-bottom:28px}small{color:#5c6b80}li{margin:8px 0}a{color:#1d568b}a:hover{color:#123d66;text-decoration-thickness:2px}a:focus-visible{outline:3px solid #e6a23c;outline-offset:3px}@media(max-width:650px){.page{margin:24px auto;padding:0 16px}}@media(prefers-color-scheme:dark){html{color-scheme:dark}body{background:#17212d;color:#f1f5f9}.eyebrow,a{color:#91c7ff}a:hover{color:#c8e4ff}.note,small{color:#bdcbd9}.skip{background:#243244}}@media(prefers-reduced-motion:reduce){html{scroll-behavior:auto}}")
            .Append("</style></head><body>");
    }

    private static string E(string value) => HtmlEncoder.Default.Encode(value);
}
