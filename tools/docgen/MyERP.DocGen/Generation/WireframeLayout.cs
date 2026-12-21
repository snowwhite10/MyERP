using System.Text;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using MyERP.DocGen.Sources;

namespace MyERP.DocGen.Generation;

/// <summary>Control kinds a wireframe can draw, derived from the "(Type)" suffix of an SRS 4.4 item.</summary>
public enum WireKind
{
    Button,
    Link,
    Input,
    Select,
    Date,
    Checkbox,
    Switch,
    TextArea,
    Picker,
    Table,
    Dialog,
    Alert,
    Panel,
    Tag,
    Image,
    Label,
}

/// <summary>One drawable control; <see cref="Number"/> is the item's position in SRS 4.4 (legend marker).</summary>
public sealed record WireControl(WireKind Kind, string Name, int Number, string RequirementId, IReadOnlyList<string> Columns);

/// <summary>
/// Turns the SRS 4.4 items of one interface into a screen-like wireframe (app frame, title bar, toolbar,
/// filter bar or form grid, tables, dialogs) with numbered markers and a legend (ADR-289).
/// </summary>
public static partial class WireframeLayout
{
    [GeneratedRegex(@"^(?<name>.*?)\s*\((?<types>[^()]*)\)\s*$")]
    private static partial Regex SegmentPattern();

    public static IReadOnlyList<WireControl> Parse(IReadOnlyList<InterfaceItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var controls = new List<WireControl>();
        for (var index = 0; index < items.Count; index++)
        {
            var item = items[index];
            var number = index + 1;
            foreach (var segment in item.Item.Split(" + ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var match = SegmentPattern().Match(segment);
                var name = match.Success ? match.Groups["name"].Value.Trim() : segment;
                var types = match.Success
                    ? match.Groups["types"].Value.Split([',', '/'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    : ["Label"];
                if (types.Length == 0) types = ["Label"];
                var names = name.Split(" / ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (names.Length == 0) names = [name];
                controls.AddRange(Expand(names, types, number, item.Id));
            }
        }

        return controls;
    }

    private static IEnumerable<WireControl> Expand(string[] names, string[] types, int number, string id)
    {
        if (types.Length == 1)
        {
            var kind = Classify(types[0], out var form);
            if (kind == WireKind.Table)
            {
                yield return new WireControl(kind, names.Length == 1 ? names[0] : string.Join(" / ", names), number, id, names.Length > 1 ? names : []);
                yield break;
            }

            if (kind == WireKind.Dialog || kind == WireKind.Alert || kind == WireKind.Panel || kind == WireKind.Image)
            {
                if (!form)
                {
                    yield return new WireControl(kind, string.Join(" / ", names), number, id, names.Length > 1 ? names : []);
                    yield break;
                }
            }

            foreach (var name in names) yield return new WireControl(kind, name, number, id, []);
            yield break;
        }

        // Several types: pair them with names in order; the last type takes the remaining names.
        for (var i = 0; i < types.Length; i++)
        {
            var kind = Classify(types[i], out _);
            if (i < types.Length - 1)
            {
                var name = i < names.Length ? names[i] : names[^1];
                yield return new WireControl(kind, name, number, id, []);
                continue;
            }

            var rest = names.Length > i ? names[i..] : [names[^1]];
            if (kind == WireKind.Table)
            {
                yield return new WireControl(kind, string.Join(" / ", rest), number, id, []);
            }
            else
            {
                foreach (var name in rest) yield return new WireControl(kind, name, number, id, []);
            }
        }
    }

    /// <summary>Maps a type word (Button, Input, Date Picker, Table, ...) to a drawable kind; <paramref name="form"/> marks multi-field forms.</summary>
    public static WireKind Classify(string type, out bool form)
    {
        var t = type.Trim().ToLowerInvariant();
        form = t is "form" or "panel fields";
        if (form) return WireKind.Input;
        if (t.Contains("dialog", StringComparison.Ordinal)) return WireKind.Dialog;
        if (t.Contains("button", StringComparison.Ordinal) || t is "edit") return WireKind.Button;
        if (t.Contains("link", StringComparison.Ordinal)) return WireKind.Link;
        if (t.Contains("table", StringComparison.Ordinal) || t.Contains("column", StringComparison.Ordinal) || t is "list" or "grid") return WireKind.Table;
        if (t.Contains("date", StringComparison.Ordinal)) return WireKind.Date;
        if (t.Contains("checkbox", StringComparison.Ordinal)) return WireKind.Checkbox;
        if (t.Contains("switch", StringComparison.Ordinal) || t.Contains("toggle", StringComparison.Ordinal)) return WireKind.Switch;
        if (t.Contains("textarea", StringComparison.Ordinal) || t.Contains("text area", StringComparison.Ordinal)) return WireKind.TextArea;
        if (t.Contains("picker", StringComparison.Ordinal) || t.StartsWith("select client", StringComparison.Ordinal)) return WireKind.Picker;
        if (t.Contains("dropdown", StringComparison.Ordinal) || t.Contains("select", StringComparison.Ordinal)) return WireKind.Select;
        if (t.Contains("input", StringComparison.Ordinal) || t.Contains("textbox", StringComparison.Ordinal) || t is "number" or "upload" or "file"
            || t.StartsWith("read-only", StringComparison.Ordinal)) return WireKind.Input;
        if (t.Contains("alert", StringComparison.Ordinal) || t.Contains("notice", StringComparison.Ordinal) || t.Contains("message", StringComparison.Ordinal)) return WireKind.Alert;
        if (t.Contains("description", StringComparison.Ordinal) || t.Contains("detail", StringComparison.Ordinal) || t.Contains("card", StringComparison.Ordinal)
            || t.Contains("panel", StringComparison.Ordinal) || t.Contains("summary", StringComparison.Ordinal)) return WireKind.Panel;
        if (t.Contains("tag", StringComparison.Ordinal) || t.Contains("badge", StringComparison.Ordinal)) return WireKind.Tag;
        if (t.Contains("image", StringComparison.Ordinal) || t.Contains("chart", StringComparison.Ordinal)) return WireKind.Image;
        return WireKind.Label;
    }

    private enum Shape
    {
        List,
        Form,
        Dialog,
    }

    private static Shape ShapeOf(string interfaceName, IReadOnlyList<WireControl> controls)
    {
        if (interfaceName.StartsWith("Select ", StringComparison.Ordinal) || interfaceName.Contains("Dialog", StringComparison.Ordinal)) return Shape.Dialog;
        if (interfaceName.Contains(" View ", StringComparison.Ordinal) || interfaceName.Contains("List", StringComparison.Ordinal)
            || interfaceName.Contains("Report", StringComparison.Ordinal) || interfaceName.Contains("Log", StringComparison.Ordinal)) return Shape.List;
        return controls.Any(c => c.Kind == WireKind.Table) && !controls.Any(c => IsField(c.Kind)) ? Shape.List : Shape.Form;
    }

    private static bool IsField(WireKind kind) =>
        kind is WireKind.Input or WireKind.Select or WireKind.Date or WireKind.Checkbox or WireKind.Switch or WireKind.TextArea or WireKind.Picker;

    private static bool IsRowAction(WireControl control) =>
        control.Kind == WireKind.Link
        || (control.Kind == WireKind.Button && Regex.IsMatch(control.Name, @"^(View|Edit|Delete|Detail|Details|Open|Copy|Void|Print|Remove|Row\b)", RegexOptions.IgnoreCase));

    /// <summary>Renders the body of the wireframe page (inside &lt;body&gt;).</summary>
    public static void Render(StringBuilder html, InterfaceDefinition definition, IReadOnlyList<InterfaceItem> items)
    {
        var controls = Parse(items);
        var shape = ShapeOf(definition.Name, controls);
        html.Append("<div class=\"app\"><header class=\"topbar\"><span class=\"logo\">MyERP</span><span class=\"crumb\">")
            .Append(E(ModuleCatalog.NameOf(definition.Module))).Append(" / ").Append(E(definition.Name))
            .Append("</span><span class=\"user\"><span class=\"avatar\"></span><span class=\"bar w60\"></span></span></header>")
            .Append("<div class=\"frame\"><nav class=\"side\" aria-label=\"Navigation placeholder\">");
        for (var i = 0; i < 9; i++)
        {
            html.Append("<span class=\"nav").Append(i == 2 ? " on" : string.Empty).Append("\"><span class=\"bar\" style=\"width:").Append(50 + (i * 7 % 40)).Append("%\"></span></span>");
        }

        html.Append("</nav><main id=\"main\" class=\"content\"><p class=\"wire\">Wireframe · SRS 4.5.1.").Append(E(definition.Key))
            .Append(" · layout derived from the SRS 4.4 items; numbers refer to the legend</p>");

        if (shape == Shape.Dialog)
        {
            html.Append("<div class=\"backdrop\"><section class=\"modal\" aria-label=\"").Append(E(definition.Name)).Append("\"><div class=\"modal-head\"><h1>")
                .Append(E(definition.Name)).Append("</h1><span class=\"close\" aria-hidden=\"true\">×</span></div>");
            Body(html, controls, Shape.List, inModal: true);
            html.Append("</section></div>");
        }
        else
        {
            html.Append("<div class=\"title-row\"><h1>").Append(E(definition.Name)).Append("</h1>");
            if (shape == Shape.List)
            {
                html.Append("<div class=\"toolbar\">");
                foreach (var button in controls.Where(c => c.Kind == WireKind.Button && !IsRowAction(c))) Button(html, button, primaryFirst: true);
                html.Append("</div>");
            }

            html.Append("</div>");
            Body(html, controls, shape, inModal: false);
        }

        Legend(html, items);
        html.Append("</main></div></div>");
    }

    private static void Body(StringBuilder html, IReadOnlyList<WireControl> controls, Shape shape, bool inModal)
    {
        foreach (var alert in controls.Where(c => c.Kind == WireKind.Alert))
        {
            html.Append("<div class=\"alert\"").Append(Req(alert)).Append('>').Append(Badge(alert)).Append("<span class=\"icon\">!</span>")
                .Append(E(alert.Name)).Append("</div>");
        }

        var fields = controls.Where(c => IsField(c.Kind)).ToList();
        var rowActions = controls.Where(IsRowAction).ToList();
        var buttons = controls.Where(c => c.Kind == WireKind.Button && !IsRowAction(c)).ToList();
        if (shape == Shape.List)
        {
            if (fields.Count > 0)
            {
                html.Append("<section class=\"filters\" aria-label=\"Filters\">");
                foreach (var field in fields) Field(html, field);
                html.Append("<span class=\"btn\">Search</span><span class=\"btn ghost\">Reset</span></section>");
            }
        }
        else if (fields.Count > 0)
        {
            html.Append("<section class=\"card form\" aria-label=\"Form\">");
            foreach (var field in fields) Field(html, field);
            html.Append("</section>");
        }

        foreach (var panel in controls.Where(c => c.Kind is WireKind.Panel or WireKind.Image or WireKind.Tag))
        {
            html.Append("<section class=\"card panel\"").Append(Req(panel)).Append('>').Append(Badge(panel)).Append("<h2>").Append(E(panel.Name)).Append("</h2>");
            if (panel.Kind == WireKind.Image)
            {
                html.Append("<div class=\"image\"></div>");
            }
            else if (panel.Kind == WireKind.Tag)
            {
                html.Append("<span class=\"tag\">").Append(E(panel.Name)).Append("</span>");
            }
            else
            {
                var terms = panel.Columns.Count > 0 ? panel.Columns : ["", "", "", ""];
                html.Append("<dl>");
                foreach (var term in terms)
                {
                    html.Append("<div><dt>").Append(term.Length > 0 ? E(term) : "<span class=\"bar w60\"></span>").Append("</dt><dd><span class=\"bar w80\"></span></dd></div>");
                }

                html.Append("</dl>");
            }

            html.Append("</section>");
        }

        var tables = controls.Where(c => c.Kind == WireKind.Table).ToList();
        for (var i = 0; i < tables.Count; i++) Table(html, tables[i], i == 0 && shape == Shape.List ? rowActions : []);
        if (rowActions.Count > 0 && (tables.Count == 0 || shape != Shape.List))
        {
            html.Append("<div class=\"links\">");
            foreach (var action in rowActions) Button(html, action, primaryFirst: false);
            html.Append("</div>");
        }

        foreach (var dialog in controls.Where(c => c.Kind == WireKind.Dialog))
        {
            html.Append("<section class=\"card dialog\"").Append(Req(dialog)).Append('>').Append(Badge(dialog)).Append("<div class=\"modal-head small\"><h2>")
                .Append(E(dialog.Name)).Append("</h2><span class=\"close\" aria-hidden=\"true\">×</span></div><div class=\"filters\"><span class=\"ctl text\"><span class=\"ph\">Keyword</span></span><span class=\"btn\">Search</span></div>");
            Grid(html, ["", "", "", ""], [], 3);
            html.Append("<div class=\"foot\"><span class=\"btn ghost\">Cancel</span><span class=\"btn primary\">OK</span></div></section>");
        }

        var labels = controls.Where(c => c.Kind == WireKind.Label).ToList();
        if (labels.Count > 0)
        {
            html.Append("<section class=\"notes\" aria-label=\"Messages and labels\">");
            foreach (var label in labels)
            {
                html.Append("<p").Append(Req(label)).Append('>').Append(Badge(label)).Append(E(label.Name)).Append("</p>");
            }

            html.Append("</section>");
        }

        if (buttons.Count > 0 && (shape != Shape.List || inModal))
        {
            html.Append("<footer class=\"foot\">");
            foreach (var button in buttons) Button(html, button, primaryFirst: true);
            html.Append("</footer>");
        }
    }

    private static void Field(StringBuilder html, WireControl field)
    {
        var wide = field.Kind == WireKind.TextArea ? " wide" : string.Empty;
        html.Append("<label class=\"field").Append(wide).Append('"').Append(Req(field)).Append('>');
        if (field.Kind is WireKind.Checkbox or WireKind.Switch)
        {
            html.Append(Badge(field)).Append("<span class=\"").Append(field.Kind == WireKind.Checkbox ? "box" : "switch").Append("\"></span><span class=\"inline\">").Append(E(field.Name)).Append("</span></label>");
            return;
        }

        html.Append("<span class=\"lbl\">").Append(Badge(field)).Append(E(field.Name)).Append("</span>");
        html.Append(field.Kind switch
        {
            WireKind.Select => "<span class=\"ctl\"><span class=\"ph\">Select</span><span class=\"caret\">▾</span></span>",
            WireKind.Date => "<span class=\"ctl\"><span class=\"ph\">YYYY-MM-DD</span><span class=\"cal\"></span></span>",
            WireKind.TextArea => "<span class=\"ctl area\"></span>",
            WireKind.Picker => "<span class=\"ctl\"><span class=\"ph\">Choose…</span><span class=\"more\">…</span></span>",
            _ => "<span class=\"ctl\"></span>",
        });
        html.Append("</label>");
    }

    private static void Button(StringBuilder html, WireControl button, bool primaryFirst)
    {
        var css = button.Kind == WireKind.Link ? "link" : primaryFirst && IsPrimary(button.Name) ? "btn primary" : "btn";
        html.Append("<span class=\"").Append(css).Append('"').Append(Req(button)).Append('>').Append(Badge(button)).Append(E(button.Name)).Append("</span>");
    }

    private static bool IsPrimary(string name) =>
        Regex.IsMatch(name, @"^(New|Create|Add|Save|Submit|Login|Log in|Sign in|Confirm|Search|Query|Run|Post|Approve|OK|Issue|Import)\b", RegexOptions.IgnoreCase);

    private static void Table(StringBuilder html, WireControl table, IReadOnlyList<WireControl> actions)
    {
        html.Append("<section class=\"card table\"").Append(Req(table)).Append('>').Append(Badge(table)).Append("<h2>").Append(E(table.Name)).Append("</h2>");
        var columns = table.Columns.Count > 0 ? table.Columns : ["", "", "", "", ""];
        Grid(html, columns, actions, 4);
        html.Append("<div class=\"pager\"><span class=\"bar w40\"></span><span class=\"pg\">‹</span><span class=\"pg on\">1</span><span class=\"pg\">2</span><span class=\"pg\">›</span></div></section>");
    }

    private static void Grid(StringBuilder html, IReadOnlyList<string> columns, IReadOnlyList<WireControl> actions, int rows)
    {
        html.Append("<table><thead><tr>");
        foreach (var column in columns) html.Append("<th>").Append(column.Length > 0 ? E(column) : "<span class=\"bar w60\"></span>").Append("</th>");
        if (actions.Count > 0) html.Append("<th>Actions</th>");
        html.Append("</tr></thead><tbody>");
        for (var row = 0; row < rows; row++)
        {
            html.Append("<tr>");
            for (var col = 0; col < columns.Count; col++) html.Append("<td><span class=\"bar\" style=\"width:").Append(40 + ((row * 13 + col * 17) % 50)).Append("%\"></span></td>");
            if (actions.Count > 0)
            {
                html.Append("<td class=\"acts\">");
                foreach (var action in actions)
                {
                    html.Append("<span class=\"link\"").Append(row == 0 ? Req(action) : string.Empty).Append('>').Append(row == 0 ? Badge(action) : string.Empty).Append(E(action.Name)).Append("</span>");
                }

                html.Append("</td>");
            }

            html.Append("</tr>");
        }

        html.Append("</tbody></table>");
    }

    private static void Legend(StringBuilder html, IReadOnlyList<InterfaceItem> items)
    {
        html.Append("<section class=\"legend\" aria-label=\"Interface items\"><h2>Interface items (SRS 4.4)</h2>");
        if (items.Count == 0)
        {
            html.Append("<p class=\"empty\">No interface items are specified in SRS 4.4.</p></section>");
            return;
        }

        html.Append("<ol>");
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            html.Append("<li class=\"item\" data-requirement-id=\"").Append(E(item.Id)).Append("\"><span class=\"badge\">").Append(i + 1).Append("</span><strong>")
                .Append(E(item.Item)).Append("</strong> <small>").Append(E(item.Id)).Append("</small> — ").Append(E(EnglishOrPending(item.Purpose, item.Id))).Append("</li>");
        }

        html.Append("</ol></section>");
    }

    private static string Badge(WireControl control) => $"<span class=\"badge\">{control.Number}</span>";

    private static string Req(WireControl control) => $" data-ref=\"{E(control.RequirementId)}\"";

    private static string E(string value) => HtmlEncoder.Default.Encode(value);

    internal static string EnglishOrPending(string value, string id) =>
        value.Any(c => c is >= '\u3400' and <= '\u9fff')
            ? $"English purpose is pending for {id}."
            : value;

    public const string Css =
        "*{box-sizing:border-box}body{margin:0;background:#eef1f5;color:#1f2937;font:14px/1.45 Arial,sans-serif}" +
        ".app{min-height:100vh;display:flex;flex-direction:column}.topbar{display:flex;align-items:center;gap:24px;height:52px;padding:0 20px;background:#1f3a5a;color:#fff}" +
        ".logo{font-weight:700;font-size:18px}.crumb{color:#c9d6e5;flex:1}.user{display:flex;align-items:center;gap:8px}.avatar{width:28px;height:28px;border-radius:50%;background:#8aa4c2}" +
        ".frame{display:flex;flex:1}.side{width:190px;background:#fff;border-right:1px solid #d5dce5;padding:16px 12px;display:flex;flex-direction:column;gap:6px}" +
        ".nav{display:block;padding:9px 10px;border-radius:4px}.nav.on{background:#e3ecf7}.nav.on .bar{background:#5b84b1}" +
        ".content{flex:1;padding:16px 24px 32px;min-width:0}.wire{margin:0 0 10px;color:#6b7686;font-size:12px;letter-spacing:.02em}" +
        ".title-row{display:flex;align-items:center;justify-content:space-between;gap:16px;margin-bottom:14px}h1{font-size:22px;margin:0}h2{font-size:15px;margin:0 0 10px}" +
        ".toolbar,.foot,.links{display:flex;flex-wrap:wrap;gap:8px;align-items:center}.foot{justify-content:flex-end;margin-top:14px}.links{margin:10px 0}" +
        ".btn{display:inline-flex;align-items:center;gap:6px;height:32px;padding:0 14px;border:1px solid #b8c3d1;border-radius:4px;background:#fff;color:#1f2937;white-space:nowrap}" +
        ".btn.primary{background:#2f6fb2;border-color:#2f6fb2;color:#fff}.btn.ghost{color:#526176}.link{color:#2f6fb2;margin-right:10px;white-space:nowrap}" +
        ".filters{display:flex;flex-wrap:wrap;align-items:flex-end;gap:12px;background:#fff;border:1px solid #d5dce5;border-radius:6px;padding:12px 14px;margin-bottom:14px}" +
        ".filters .field{width:200px}.card{background:#fff;border:1px solid #d5dce5;border-radius:6px;padding:14px 16px;margin-bottom:14px;position:relative}" +
        ".form{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:14px 24px}.field{display:flex;flex-direction:column;gap:4px;position:relative}.field.wide{grid-column:1/-1}" +
        ".lbl{display:flex;align-items:center;color:#374151;font-size:13px}.inline{display:inline-block;margin-left:8px}.field:has(.box),.field:has(.switch){flex-direction:row;align-items:center;padding-top:20px}" +
        ".ctl{display:flex;align-items:center;justify-content:space-between;height:32px;padding:0 10px;border:1px solid #b8c3d1;border-radius:4px;background:#fff}" +
        ".ctl.area{height:72px}.ph{color:#9aa5b4}.caret,.more{color:#6b7686}.cal{width:14px;height:14px;border:2px solid #9aa5b4;border-radius:2px}" +
        ".box{width:16px;height:16px;border:1px solid #8b97a7;border-radius:3px;background:#fff}.switch{width:34px;height:18px;border-radius:9px;background:#b8c3d1}" +
        "table{width:100%;border-collapse:collapse}th{background:#f3f5f8;text-align:left;font-weight:600;font-size:13px}th,td{padding:9px 10px;border-bottom:1px solid #e5e9ef}" +
        ".acts{white-space:nowrap}.pager{display:flex;align-items:center;justify-content:flex-end;gap:6px;margin-top:10px}.pager .bar{margin-right:auto}" +
        ".pg{display:inline-flex;align-items:center;justify-content:center;width:26px;height:26px;border:1px solid #d5dce5;border-radius:4px}.pg.on{border-color:#2f6fb2;color:#2f6fb2}" +
        ".bar{display:inline-block;height:9px;border-radius:5px;background:#d9dfe7}.w40{width:40%}.w60{width:60%}.w80{width:80%}.user .bar{width:70px}" +
        ".alert{display:flex;align-items:center;gap:8px;background:#fff7e6;border:1px solid #f0c36d;border-radius:6px;padding:9px 12px;margin-bottom:10px;position:relative}" +
        ".icon{display:inline-flex;align-items:center;justify-content:center;width:18px;height:18px;border-radius:50%;background:#e6a23c;color:#fff;font-weight:700;font-size:12px}" +
        "dl{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:8px 24px;margin:0}dl div{display:grid;grid-template-columns:140px 1fr;gap:8px}dt{color:#526176}dd{margin:0}" +
        ".image{height:160px;border-radius:4px;background:repeating-linear-gradient(45deg,#eef1f5,#eef1f5 10px,#e2e7ee 10px,#e2e7ee 20px)}.tag{display:inline-block;padding:2px 8px;border-radius:10px;background:#e3ecf7;color:#2f5d8c}" +
        ".notes{margin:6px 0 0;color:#4b5563}.notes p{margin:4px 0;padding:6px 10px;border-left:3px solid #c3ccd8;background:#f8f9fb;position:relative}" +
        ".backdrop{background:rgba(31,41,55,.35);padding:32px;border-radius:6px}.modal{max-width:880px;margin:0 auto;background:#fff;border-radius:8px;padding:0 18px 16px;box-shadow:0 8px 24px rgba(0,0,0,.2)}" +
        ".modal-head{display:flex;align-items:center;justify-content:space-between;padding:14px 0;margin-bottom:12px;border-bottom:1px solid #e5e9ef}.modal-head.small{padding:0 0 8px}.close{color:#6b7686;font-size:20px}" +
        ".dialog{max-width:760px;box-shadow:0 6px 18px rgba(0,0,0,.12)}.dialog .filters{border:0;padding:0}.dialog .ctl{width:260px}" +
        ".badge{display:inline-flex;align-items:center;justify-content:center;min-width:18px;height:18px;padding:0 4px;border-radius:9px;background:#d9480f;color:#fff;font-size:11px;font-weight:700;line-height:1;margin-right:6px;flex:none}" +
        ".card>.badge{position:absolute;top:-8px;left:-8px}.legend{margin-top:22px;padding-top:12px;border-top:1px dashed #b8c3d1;color:#374151;font-size:12.5px}" +
        ".legend ol{list-style:none;margin:0;padding:0;columns:2;column-gap:28px}.legend li{break-inside:avoid;margin:0 0 6px}.legend small{color:#6b7686}.empty{color:#526176}";
}
