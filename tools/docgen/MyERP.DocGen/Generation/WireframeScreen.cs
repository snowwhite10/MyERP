using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using MyERP.DocGen.Sources;

namespace MyERP.DocGen.Generation;

/// <summary>One visible block of a screen; coordinates are relative to the content area (tests/e2e/extract-ui-layout.mjs).</summary>
public sealed record ScreenBlock(
    [property: JsonPropertyName("k")] string Kind,
    [property: JsonPropertyName("x")] int X,
    [property: JsonPropertyName("y")] int Y,
    [property: JsonPropertyName("w")] int Width,
    [property: JsonPropertyName("h")] int Height,
    [property: JsonPropertyName("t")] string? Text = null,
    [property: JsonPropertyName("ph")] string? Hint = null,
    [property: JsonPropertyName("n")] string? Names = null,
    [property: JsonPropertyName("s")] int FontSize = 14,
    [property: JsonPropertyName("b")] int Bold = 0,
    [property: JsonPropertyName("a")] string? Align = null,
    [property: JsonPropertyName("v")] int On = 0,
    [property: JsonPropertyName("p")] int Primary = 0,
    [property: JsonPropertyName("d")] int Disabled = 0,
    [property: JsonPropertyName("l")] int Layer = 0,
    [property: JsonPropertyName("i")] int Indent = 0);

public sealed record ScreenArea(
    [property: JsonPropertyName("x")] int X,
    [property: JsonPropertyName("y")] int Y,
    [property: JsonPropertyName("w")] int Width,
    [property: JsonPropertyName("h")] int Height);

/// <summary>Layout of an implemented screen (docs/05-doc-sources/ui-shots/layout/{interface}.json, ADR-295).</summary>
public sealed record ScreenLayout(
    [property: JsonPropertyName("frame")] bool Frame,
    [property: JsonPropertyName("width")] int Width,
    [property: JsonPropertyName("active")] string? Active,
    [property: JsonPropertyName("modal")] ScreenArea? Modal,
    [property: JsonPropertyName("items")] IReadOnlyList<ScreenBlock> Items)
{
    public static ScreenLayout Load(string path) =>
        JsonSerializer.Deserialize<ScreenLayout>(File.ReadAllText(path, Encoding.UTF8))
        ?? throw new InvalidDataException($"Screen layout is empty: {path}");
}

/// <summary>
/// Draws the greyscale wireframe of an implemented interface from its screen layout, with the same sections and field
/// order as the screen, and places the SRS 4.4 item numbers on the matching blocks.
/// </summary>
public static partial class WireframeScreen
{
    private const int BadgeSize = 18;

    [GeneratedRegex("[a-z0-9%]+")]
    private static partial Regex WordPattern();

    private static readonly HashSet<string> Ignored = new(StringComparer.Ordinal)
    {
        "the", "a", "an", "of", "and", "or", "for", "to", "by", "in", "on", "no", "field", "code", "button", "form", "table", "list", "range",
        "md", "sd", "pur", "inv", "fi", "sys", "bi", "erp", "all",
    };

    private static readonly Dictionary<string, string> Same = new(StringComparer.Ordinal)
    {
        ["client"] = "customer", ["product"] = "item", ["outbound"] = "delivery", ["inbound"] = "receipt", ["keyword"] = "search", ["filter"] = "search",
        ["query"] = "search", ["through"] = "to", ["qty"] = "quantity", ["create"] = "new", ["add"] = "new", ["choose"] = "pick", ["select"] = "pick",
        ["picker"] = "pick", ["login"] = "sign", ["log"] = "sign", ["enabled"] = "active", ["uom"] = "unit", ["measurement"] = "unit", ["captcha"] = "verification",
        ["discard"] = "cancel", ["refresh"] = "reload", ["note"] = "remark", ["remarks"] = "remark", ["contacts"] = "contact", ["business"] = "document",
    };

    /// <summary>Numbered marker of one SRS 4.4 item; <see cref="Block"/> is null when the drawn state of the screen shows no matching block.</summary>
    public sealed record Marker(int Number, ScreenBlock? Block);

    /// <summary>Finds the block of each control: kinds must be compatible, then the best word overlap of names wins.</summary>
    /// <remarks>Words of the interface name itself (for example "order") say little about a single control and count less.</remarks>
    public static IReadOnlyList<Marker> Match(ScreenLayout layout, IReadOnlyList<WireControl> controls, string interfaceName)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(controls);
        var common = Words(interfaceName);
        var markers = new List<Marker>();
        var taken = new HashSet<ScreenBlock>(ReferenceEqualityComparer.Instance);
        foreach (var item in controls.GroupBy(c => c.Number))
        {
            ScreenBlock? best = null;
            var bestScore = 0.0;
            foreach (var (kind, wanted) in item.SelectMany(c => c.Name.Split([" and ", " & "], StringSplitOptions.RemoveEmptyEntries).Select(n => (c.Kind, Words(n)))))
            {
                foreach (var block in layout.Items)
                {
                    var fit = Fit(kind, block.Kind);
                    if (fit == 0 || (layout.Modal is not null && block.Layer == 0)) continue; // the page behind a dialog is only context
                    var score = Overlap(wanted, Words($"{block.Text} {block.Names} {block.Hint}{(block.Kind == "date" ? " date" : string.Empty)}", all: true), Words(block.Text ?? string.Empty), common) * fit;
                    if (score <= 0) continue;
                    if (taken.Contains(block)) score *= 0.5;
                    if (score > bestScore + 1e-9)
                    {
                        bestScore = score;
                        best = block;
                    }
                }
            }

            if (bestScore < 0.45) best = Fallback(layout, item, taken);
            if (best is not null) taken.Add(best);
            markers.Add(new Marker(item.Key, best));
        }

        return markers;
    }

    private static ScreenBlock? Fallback(ScreenLayout layout, IEnumerable<WireControl> item, HashSet<ScreenBlock> taken)
    {
        // A screen with one table, or one search box, needs no matching words.
        var layer = layout.Modal is null ? 0 : 1;
        foreach (var control in item)
        {
            if (control.Kind == WireKind.Table)
            {
                var table = layout.Items.Where(b => b.Kind == "table" && b.Layer == layer && !taken.Contains(b)).MaxBy(b => (long)b.Width * b.Height);
                if (table is not null) return table;
            }
            else if (control.Kind is WireKind.Input or WireKind.Label && Words(control.Name).Contains("search"))
            {
                var input = layout.Items.FirstOrDefault(b => b.Kind == "input" && b.Layer == layer && !taken.Contains(b));
                if (input is not null) return input;
            }
        }

        return null;
    }

    private static double Fit(WireKind wanted, string kind) => wanted switch
    {
        WireKind.Button or WireKind.Link => kind switch { "button" or "link" => 1, "file" => 0.7, "text" => 0.3, _ => 0 },
        WireKind.Table => kind switch { "table" => 1, "text" => 0.4, "box" => 0.5, _ => 0 },
        WireKind.Alert => kind switch { "alert" => 1, "text" => 0.6, _ => 0 },
        WireKind.Panel or WireKind.Dialog or WireKind.Tag or WireKind.Label => kind switch { "text" => 1, "box" or "tag" or "alert" => 0.9, "icon" or "rule" => 0, _ => 0.8 },
        WireKind.Image => kind switch { "image" or "chart" => 1, "text" => 0.8, "box" => 0.7, "button" or "file" => 0.6, _ => 0 },
        WireKind.Checkbox or WireKind.Switch => kind switch { "check" or "switch" or "radio" => 1, "select" => 0.7, "text" => 0.6, "button" => 0.5, _ => 0 },
        WireKind.Picker => kind switch { "button" or "input" or "select" or "date" => 1, "text" => 0.6, _ => 0 },
        _ => kind switch { "input" or "select" or "date" or "area" or "file" => 1, "check" or "radio" or "switch" => 0.7, "button" => 0.7, "text" => 0.6, _ => 0 },
    };

    private static double Overlap(HashSet<string> wanted, HashSet<string> names, HashSet<string> text, HashSet<string> common)
    {
        if (wanted.Count == 0 || names.Count == 0) return 0;
        double Weight(string word) => common.Contains(word) ? 0.3 : 1;
        var hits = wanted.Where(names.Contains).Sum(Weight);
        if (hits <= 0) return 0;
        // Coverage of the item name decides; a short own text with the same words breaks ties.
        return (hits / wanted.Sum(Weight)) + (0.2 * hits / names.Count) + (text.Count > 0 && text.SetEquals(wanted) ? 0.2 : 0);
    }

    internal static HashSet<string> Words(string value, bool all = false)
    {
        var words = WordPattern().Matches(value.ToLowerInvariant()).Select(m => m.Value)
            .Select(w => w.Length > 3 && w.EndsWith('s') && !w.EndsWith("ss", StringComparison.Ordinal) && !w.EndsWith("us", StringComparison.Ordinal) ? w[..^1] : w)
            .Select(w => Same.GetValueOrDefault(w, w)).ToHashSet(StringComparer.Ordinal);
        if (all) return words;
        var useful = words.Where(w => !Ignored.Contains(w)).ToHashSet(StringComparer.Ordinal);
        return useful.Count > 0 ? useful : words;
    }

    /// <summary>Content width of the 1280 px wireframe render window after the 220 px side bar.</summary>
    private const int RenderPageWidth = 1060;

    /// <summary>Draws the content area (absolute positions inside a relative container) with the markers.</summary>
    public static void Draw(StringBuilder html, ScreenLayout layout, IReadOnlyList<Marker> markers)
    {
        ArgumentNullException.ThrowIfNull(html);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(markers);
        var page = layout.Items.Where(b => b.Layer == 0 && b.X >= 0 && b.Y >= 0 && !IsBackdrop(b)).ToList();
        var modal = layout.Modal;
        var bottom = modal is null
            ? page.Select(b => b.Y + b.Height).DefaultIfEmpty(200).Max() + 24
            : Math.Max(modal.Y + modal.Height + 40, 520);
        var right = page.Select(b => b.X + b.Width).DefaultIfEmpty(0).Max();
        // A screen wider than the page (wide reports) widens the frame with it. The wireframe renders in a 1280 px
        // window, so compare with that page width too: a report captured in a widened window has a wider layout.Width.
        if (layout.Frame && right > Math.Min(layout.Width, RenderPageWidth)) html.Append("<style>.app{min-width:").Append(Px(right + 220 + 24)).Append("}</style>");
        html.Append("<div class=\"screen\" style=\"height:").Append(Px(bottom)).Append(";min-width:").Append(Px(Math.Max(right, 0))).Append("\">");
        foreach (var block in page.Where(b => modal is null || b.Y + b.Height <= bottom)) Block(html, block);
        if (modal is not null)
        {
            html.Append("<div class=\"mask\"></div><div class=\"wmodal\" style=\"").Append(At(modal.X, modal.Y, modal.Width, modal.Height)).Append("\"></div>");
            foreach (var block in layout.Items.Where(b => b.Layer == 1 && !IsBackdrop(b))) Block(html, block);
        }

        foreach (var group in markers.Where(m => m.Block is not null).GroupBy(m => m.Block!, ReferenceEqualityComparer.Instance))
        {
            var block = (ScreenBlock)group.Key!;
            var index = 0;
            foreach (var marker in group)
            {
                // Upper right corner of the block (labels start at the left), or just after a text.
                var text = block.Kind == "text";
                var x = text ? block.X + block.Width + 3 + (index++ * (BadgeSize + 2)) : block.X + block.Width - (BadgeSize / 2) - (index++ * (BadgeSize + 2));
                if (block.Kind is "check" or "radio") x = block.X - BadgeSize - 4; // its label follows on the right
                x = Math.Clamp(x, 0, Math.Max(0, Math.Max(layout.Width, right) - BadgeSize - 4));
                var y = Math.Max(0, block.Kind is "check" or "radio" ? block.Y - 2 : text ? block.Y + ((Math.Min(block.Height, 30) - BadgeSize) / 2) - 1 : block.Y - 10);
                if (text && layout.Items.Any(b => b.Layer == block.Layer && !ReferenceEquals(b, block) && b.Kind is not ("table" or "box" or "head" or "alert" or "rule")
                    && b.X < x + BadgeSize && b.X + b.Width > x && b.Y < y + BadgeSize && b.Y + b.Height > y))
                {
                    y = Math.Max(0, block.Y - BadgeSize + 3); // something follows the text: move above it
                }

                html.Append("<span class=\"badge pin\" style=\"left:").Append(Px(x)).Append(";top:").Append(Px(y)).Append("\">")
                    .Append(marker.Number).Append("</span>");
            }
        }

        html.Append("</div>");
    }

    /// <summary>Page-sized backgrounds and one-line message areas are layout containers, not visible boxes.</summary>
    private static bool IsBackdrop(ScreenBlock b) => b.Kind == "box" && (b.Height <= 26 || (b.Width >= 1000 && b.Height >= 700 && b.X == 0));

    private static void Block(StringBuilder html, ScreenBlock b)
    {
        var at = At(b.X, b.Y, b.Width, b.Height);
        switch (b.Kind)
        {
            case "text":
                var lines = Math.Max(1, (int)Math.Round(b.Height / (b.FontSize * 1.45)));
                html.Append("<span class=\"wt").Append(b.Bold == 1 || b.FontSize >= 18 ? " wb" : string.Empty).Append(lines == 1 ? " one" : string.Empty).Append(b.Align == "r" ? " wr" : string.Empty)
                    .Append("\" style=\"").Append(At(b.X, b.Y, b.Width + 3, b.Height)).Append(";font-size:").Append(Px(b.FontSize))
                    .Append(";line-height:").Append(Px(Math.Max(1, b.Height / lines))).Append(b.Indent > 0 ? ";text-indent:" + Px(b.Indent) : string.Empty).Append("\">").Append(E(b.Text)).Append("</span>");
                break;
            case "button":
                Element(html, b.Primary == 1 ? "wbtn wprimary" : b.Disabled == 1 ? "wbtn woff" : "wbtn", at, $"font-size:{Px(b.FontSize)}", b.Text is null ? "<i class=\"wico\"></i>" : E(b.Text));
                break;
            case "link":
                Element(html, "wlink", at, $"font-size:{Px(b.FontSize)}", b.Text is null ? "<i class=\"wico\"></i>" : $"<u>{E(b.Text)}</u>");
                break;
            case "input" or "area" or "select" or "date" or "file":
                var value = b.Text is null ? $"<em>{E(b.Hint ?? (b.Kind == "file" ? "Choose file" : string.Empty))}</em>" : $"<span>{E(b.Text)}</span>";
                Element(html, (b.Kind == "area" ? "wctl wtop" : "wctl") + (b.Disabled == 1 ? " woff" : string.Empty), at, null,
                    value + (b.Kind switch { "select" => "<b>▾</b>", "date" => "<i class=\"cal\"></i>", _ => string.Empty }));
                break;
            case "check":
                Element(html, "wcheck", at, null, b.On == 1 ? "✕" : string.Empty);
                break;
            case "radio":
                Element(html, "wcheck wround", at, null, b.On == 1 ? "●" : string.Empty);
                break;
            case "switch":
                Element(html, b.On == 1 ? "wswitch won" : "wswitch", at, null, "<i></i>");
                break;
            case "tag":
                Element(html, "wtag", at, $"font-size:{Px(b.FontSize)}", E(b.Text));
                break;
            case "icon":
                Element(html, "wicon", at, null, string.Empty);
                break;
            case "image" or "chart":
                Element(html, "wcross", at, null, b.Height >= 60 ? $"<span>{(b.Kind == "chart" ? "Chart" : "Image")}</span>" : string.Empty);
                break;
            case "head" or "rule" or "table" or "box" or "alert":
                Element(html, "w" + b.Kind, at, null, string.Empty);
                break;
            default:
                throw new InvalidDataException($"Unknown screen block kind '{b.Kind}'.");
        }
    }

    private static void Element(StringBuilder html, string css, string at, string? style, string content) =>
        html.Append("<div class=\"").Append(css).Append("\" style=\"").Append(at).Append(style is null ? string.Empty : ";" + style).Append("\">").Append(content).Append("</div>");

    private static string At(int x, int y, int width, int height) => $"left:{Px(x)};top:{Px(y)};width:{Px(width)};height:{Px(height)}";

    private static string Px(int value) => value.ToString(CultureInfo.InvariantCulture) + "px";

    private static string E(string? value) => HtmlEncoder.Default.Encode(value ?? string.Empty);

    public const string Css =
        ".screen{position:relative;margin:0 -24px 8px}.screen>*{position:absolute}.screen .wt{color:#222;overflow-wrap:break-word}.wt.one{white-space:nowrap;overflow:hidden}.wt.wr{text-align:right}.wt.wb{font-weight:600}" +
        ".wbtn{display:flex;align-items:center;justify-content:center;border:1.5px solid #555;border-radius:3px;background:#ececec;color:#222;white-space:nowrap;overflow:hidden}.wbtn.wprimary{background:#666;color:#fff}.woff{border-style:dashed!important;color:#888!important}" +
        ".wlink{display:flex;align-items:center;color:#333;white-space:nowrap}.wico{display:inline-block;width:12px;height:12px;border:1.5px solid #777;border-radius:3px}" +
        ".wctl{display:flex;align-items:center;justify-content:space-between;gap:6px;border:1.5px solid #888;background:#fff;padding:0 9px;overflow:hidden;white-space:nowrap;color:#222}.wctl.wtop{align-items:flex-start;padding-top:5px}.wctl em{color:#8c8c8c;font-style:italic}.wctl b{color:#555;font-weight:400}" +
        ".wcheck{display:flex;align-items:center;justify-content:center;border:1.5px solid #555;background:#fff;font-size:10px;line-height:1;color:#222}.wround{border-radius:50%}.wswitch{border:1.5px solid #555;border-radius:12px;background:#fff}.wswitch i{position:absolute;top:2px;bottom:2px;left:2px;width:40%;border-radius:50%;background:#777}.wswitch.won i{left:auto;right:2px}" +
        ".wtag{display:flex;align-items:center;justify-content:center;border:1px dashed #666;border-radius:9px;background:#fff;color:#333;white-space:nowrap}.wicon{border:1.5px solid #999;border-radius:3px}" +
        ".wcross{display:flex;align-items:center;justify-content:center;border:1.5px solid #888;background:linear-gradient(to top right,transparent calc(50% - 1px),#aaa,transparent calc(50% + 1px)),linear-gradient(to bottom right,transparent calc(50% - 1px),#aaa,transparent calc(50% + 1px)),#f4f4f4}.wcross span{background:#fff;border:1px solid #888;padding:2px 12px}" +
        ".whead{background:#dedede}.wrule{background:#c4c4c4}.wtable{border:1px solid #a8a8a8;background:#fff}.wbox{border:1px dashed #9a9a9a;background:#fff}.walert{border:1.5px solid #777;background:#efefef}" +
        ".mask{inset:0;background:rgba(0,0,0,.28)}.wmodal{background:#fff;border:2px solid #444}.badge.pin{margin:0;z-index:2;border:1.5px solid #fff;height:20px;min-width:20px}" +
        ".solo{min-height:560px;padding:12px 24px 32px;background:#fff}.solo .screen{outline:1px solid #bbb}";

    /// <summary>Legend note for items without a marker, usually controls of another state of the interface.</summary>
    public const string OtherState = "not marked in this view";
}
