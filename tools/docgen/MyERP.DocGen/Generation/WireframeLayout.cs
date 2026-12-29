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


    /// <summary>Wireframe interface type; each type has a complete standard layout (WU-DOC-P1-WIREFRAME).</summary>
    public enum WireframeKind
    {
        List,
        Form,
        Detail,
        Dialog,
    }

    [GeneratedRegex(@"\b(Create|Edit|Import|Account Map|Calculation|Document Page|Revise|Issue)\b")]
    private static partial Regex FormName();

    [GeneratedRegex(@"\b(Details|Detail|Image)\b")]
    private static partial Regex DetailName();

    [GeneratedRegex(@"\b(View|List|Report|Log|Inbox|Trace|Comparison|Maintenance|Management|Whitelist|Rate|Conversion|Location|Delegation)\b")]
    private static partial Regex ListName();

    public static WireframeKind KindOf(string interfaceName, IReadOnlyList<WireControl> controls)
    {
        ArgumentNullException.ThrowIfNull(interfaceName);
        ArgumentNullException.ThrowIfNull(controls);
        if (interfaceName.StartsWith("Select ", StringComparison.Ordinal) || interfaceName.Contains("Dialog", StringComparison.Ordinal)
            || interfaceName.Contains("Prompt Box", StringComparison.Ordinal)
            || interfaceName.Contains("Confirmation Box", StringComparison.Ordinal)) return WireframeKind.Dialog;
        if (FormName().IsMatch(interfaceName)) return WireframeKind.Form;
        if (DetailName().IsMatch(interfaceName)) return WireframeKind.Detail;
        if (ListName().IsMatch(interfaceName)) return WireframeKind.List;
        return controls.Any(c => IsField(c.Kind)) && !controls.Any(c => c.Kind == WireKind.Table) ? WireframeKind.Form : WireframeKind.List;
    }

    private static bool IsField(WireKind kind) =>
        kind is WireKind.Input or WireKind.Select or WireKind.Date or WireKind.Checkbox or WireKind.Switch or WireKind.TextArea or WireKind.Picker;

    private static bool IsRowAction(WireControl control) =>
        control.Kind == WireKind.Link
        || (control.Kind == WireKind.Button && Regex.IsMatch(control.Name, @"^(View|Edit|Delete|Detail|Details|Open|Copy|Void|Print|Remove|Row\b)", RegexOptions.IgnoreCase));

    private sealed class Canvas(StringBuilder html, WireframeData data, string entity, bool editMode)
    {
        public StringBuilder Html { get; } = html;

        public WireframeData Data { get; } = data;

        public string Entity { get; } = entity;

        public bool EditMode { get; } = editMode;

        /// <summary>True once an unnumbered standard-layout element was drawn.</summary>
        public bool Filled { get; set; }
    }

    /// <summary>
    /// Renders the body of the wireframe page (inside &lt;body&gt;). With a <paramref name="screen"/> layout the wireframe
    /// follows the implemented screen (ADR-295); without one it uses the standard layout of the interface type (ADR-291).
    /// <paramref name="planned"/> marks the SDS 4.2 variant of an interface that is not implemented yet.
    /// </summary>
    public static void Render(StringBuilder html, InterfaceDefinition definition, IReadOnlyList<InterfaceItem> items, WireframeData? data = null,
        ScreenLayout? screen = null, bool planned = false)
    {
        ArgumentNullException.ThrowIfNull(html);
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(items);
        data ??= WireframeData.Empty;
        var controls = Parse(items);
        if (screen is not null)
        {
            ScreenBody(html, definition, items, data, controls, screen);
            return;
        }

        var kind = KindOf(definition.Name, controls);
        var entity = EntityOf(definition.Name);
        var edit = kind == WireframeKind.Detail || Regex.IsMatch(definition.Name, @"\b(Edit|Maintenance|Revise|Account Map|Settings)\b");
        var canvas = new Canvas(html, data, entity, edit);
        Frame(html, definition, data, entity);
        if (planned)
        {
            html.Append("<p class=\"planned\">Planned interface – design wireframe, not implemented in the current release (SDS 4.2.1.").Append(E(definition.Key)).Append(")</p>");
        }

        html.Append("<p class=\"wire\">Wireframe · SRS 4.5.1.").Append(E(definition.Key)).Append(" · ").Append(KindText(kind))
            .Append(" layout; numbered markers refer to the SRS 4.4 items in the legend</p>");
        switch (kind)
        {
            case WireframeKind.Dialog:
                DialogBody(canvas, definition, controls);
                break;
            case WireframeKind.Form:
                FormBody(canvas, definition, controls);
                break;
            case WireframeKind.Detail:
                DetailBody(canvas, definition, controls);
                break;
            default:
                ListBody(canvas, definition, controls);
                break;
        }

        Legend(canvas, items, kind);
        html.Append("</main></div></div>");
    }

    private static void ScreenBody(StringBuilder html, InterfaceDefinition definition, IReadOnlyList<InterfaceItem> items, WireframeData data,
        IReadOnlyList<WireControl> controls, ScreenLayout screen)
    {
        var note = $"<p class=\"wire\">Wireframe · SRS 4.5.1.{E(definition.Key)} · numbered markers refer to the SRS 4.4 items in the legend; sample values are illustrative</p>";
        var markers = WireframeScreen.Match(screen, controls, definition.Name);
        if (screen.Frame)
        {
            Frame(html, definition, data, string.IsNullOrEmpty(screen.Active) ? EntityOf(definition.Name) : screen.Active);
        }
        else
        {
            html.Append("<main id=\"main\" class=\"solo\">"); // sign-in and password pages have no navigation frame
        }

        html.Append(note);
        WireframeScreen.Draw(html, screen, markers);
        Legend(new Canvas(html, data, string.Empty, editMode: false), items, WireframeKind.List, markers.Where(m => m.Block is null).Select(m => m.Number).ToHashSet());
        html.Append(screen.Frame ? "</main></div></div>" : "</main>");
    }

    private static string KindText(WireframeKind kind) => kind switch
    {
        WireframeKind.Form => "Create / edit page",
        WireframeKind.Detail => "Detail page",
        WireframeKind.Dialog => "Dialog",
        _ => "List page",
    };

    internal static string EntityOf(string interfaceName)
    {
        var name = Regex.Replace(interfaceName, @"\b(Interface|View|Create|Edit|Maintenance|Management|Page|Template|Select|Import|Details|Issue|Revise)\b", " ");
        name = Regex.Replace(name, @"\s*/\s*", " ");
        return Regex.Replace(name, @"\s+", " ").Trim();
    }

    private static readonly (string Name, string Icon)[] Groups =
    [
        ("Sales", "▤"), ("Purchasing", "▤"), ("Finance", "▤"), ("Inventory", "▤"), ("Reports", "▤"), ("Master data", "▦"), ("System", "⚙"),
    ];

    /// <summary>Menu group of the interface, by module name because module numbers can change (ADR-298, ADR-308).</summary>
    private static string GroupOf(InterfaceDefinition definition) => ModuleCatalog.NameOf(definition.Module) switch
    {
        "Sales" => "Sales",
        "Purchase" => "Purchasing",
        "Inventory" => "Inventory",
        "Accounting" => "Finance",
        "Report" => "Reports",
        "Settings" when !definition.Location.File.Replace('\\', '/').Contains("/SYS/", StringComparison.Ordinal) => "Master data",
        _ => "System",
    };

    private static void Frame(StringBuilder html, InterfaceDefinition definition, WireframeData data, string entity)
    {
        var home = entity == "Home";
        var active = home ? string.Empty : GroupOf(definition);
        html.Append("<div class=\"app\"><nav class=\"side\" aria-label=\"Navigation\"><div class=\"brand\"><span class=\"mark\">M</span>MyERP</div>")
            .Append(home ? "<span class=\"nav on\">" : "<span class=\"nav\">").Append("<span class=\"ico\">⌂</span>Home</span>");
        foreach (var (name, icon) in Groups)
        {
            var open = name == active;
            html.Append("<span class=\"nav").Append(open ? " open" : string.Empty).Append("\"><span class=\"ico\">").Append(icon).Append("</span>").Append(E(name))
                .Append("<span class=\"chev\">").Append(open ? "▴" : "▾").Append("</span></span>");
            if (open)
            {
                html.Append("<span class=\"sub\"><span class=\"bar w60\"></span></span><span class=\"sub on\">").Append(E(entity.Length > 0 ? entity : definition.Name))
                    .Append("</span><span class=\"sub\"><span class=\"bar w40\"></span></span>");
            }
        }

        html.Append("</nav><div class=\"main\"><header class=\"topbar\"><span class=\"ham\">☰</span><span class=\"crumb\">")
            .Append(E(ModuleCatalog.NameOf(definition.Module))).Append(" / ").Append(E(definition.Name))
            .Append("</span><span class=\"tb dot\"></span><span class=\"tb sel\">MY01 Acme Trading Sdn. Bhd.</span><span class=\"tb\">en</span><span class=\"tb dot\"></span>")
            .Append("<span class=\"tb\">admin</span><span class=\"tb\">Change password</span><span class=\"tb\">Personal settings</span></header><main id=\"main\" class=\"content\">");
    }

    // ---------- List ----------
    private static void ListBody(Canvas c, InterfaceDefinition definition, IReadOnlyList<WireControl> controls)
    {
        var html = c.Html;
        var buttons = controls.Where(x => x.Kind == WireKind.Button && !IsRowAction(x)).ToList();
        var report = Regex.IsMatch(definition.Name, @"\b(Report|Trace|Valuation|Comparison|Inbox|Log)\b");
        html.Append("<div class=\"title-row\"><h1>").Append(E(Title(definition.Name))).Append("</h1><div class=\"toolbar\">");
        foreach (var button in buttons) Button(html, button, primaryFirst: true);
        if (buttons.Count == 0)
        {
            Filler(c, report ? "<span class=\"btn\">Export</span>" : $"<span class=\"btn primary\">New {E(Lower(c.Entity))}</span>");
        }

        html.Append("</div></div>");
        Alerts(c, controls);
        var allFields = controls.Where(x => IsField(x.Kind)).ToList();
        var maintain = !report && allFields.Count > 3 && Regex.IsMatch(definition.Name, @"\b(Maintenance|Management|Rate|Conversion|Location|Whitelist|Delegation)\b");
        var fields = maintain ? [] : allFields;
        var editor = maintain ? allFields : [];
        html.Append("<section class=\"filters\" aria-label=\"Filters\">");
        foreach (var field in fields) Field(c, field, null, inFilter: true);
        if (fields.Count < 2) FillerFilters(c, fields.Count);
        html.Append("<span class=\"btn primary\">Search</span><span class=\"btn\">Reset</span></section>");
        Panels(c, controls);
        var rowActions = controls.Where(IsRowAction).ToList();
        var tables = controls.Where(x => x.Kind == WireKind.Table).ToList();
        var listColumns = ListColumns(c.Data.Header);
        if (tables.Count == 0)
        {
            c.Filled = true;
            DataTable(c, null, null, listColumns.Count > 0 ? listColumns : GenericListColumns(c.Entity), report ? rowActions : ActionsOrDefault(c, rowActions), 5, pager: true, editable: false);
        }

        for (var i = 0; i < tables.Count; i++)
        {
            var columns = ColumnsOf(c, tables[i], listColumns);
            DataTable(c, tables[i], null, columns, i == 0 ? (report ? rowActions : ActionsOrDefault(c, rowActions)) : [], i == 0 ? 5 : 3, pager: i == 0, editable: false);
        }

        if (editor.Count > 0)
        {
            html.Append("<section class=\"card\" aria-label=\"Editor\"><h2>").Append(E(c.Entity.Length > 0 ? c.Entity : "Record")).Append(" details</h2><div class=\"form\">");
            foreach (var field in editor) Field(c, field, SampleFor(c, field), inFilter: false);
            html.Append("</div></section>");
        }

        Dialogs(c, controls);
        Notes(c, controls);
    }

    private static void FillerFilters(Canvas c, int existing)
    {
        var html = c.Html;
        c.Filled = true;
        html.Append("<label class=\"field\"><span class=\"lbl\">Keyword</span><span class=\"ctl\"><span class=\"ph\">Code or name…</span></span></label>");
        if (existing == 0)
        {
            var hasStatus = c.Data.Header.Any(x => x.Name.Contains("status", StringComparison.OrdinalIgnoreCase));
            html.Append("<label class=\"field\"><span class=\"lbl\">").Append(hasStatus ? "Status" : "Category").Append("</span><span class=\"ctl\"><span>All</span><span class=\"caret\">▾</span></span></label>");
        }

        if (c.Data.Header.Any(x => x.DataType is "date" or "datetime2" && !x.Name.EndsWith("_at", StringComparison.Ordinal)) || existing == 0)
        {
            html.Append("<label class=\"field narrow\"><span class=\"lbl\">From</span><span class=\"ctl\"><span class=\"ph\">yyyy/mm/dd</span><span class=\"cal\"></span></span></label>")
                .Append("<label class=\"field narrow\"><span class=\"lbl\">To</span><span class=\"ctl\"><span class=\"ph\">yyyy/mm/dd</span><span class=\"cal\"></span></span></label>");
        }
    }

    private static List<WireControl> ActionsOrDefault(Canvas c, List<WireControl> actions)
    {
        if (actions.Count > 0) return actions;
        c.Filled = true;
        return [new WireControl(WireKind.Link, "View", 0, string.Empty, []), new WireControl(WireKind.Link, "Edit", 0, string.Empty, [])];
    }

    // ---------- Form ----------
    private static void FormBody(Canvas c, InterfaceDefinition definition, IReadOnlyList<WireControl> controls)
    {
        var html = c.Html;
        var import = definition.Name.Contains("Import", StringComparison.Ordinal);
        html.Append("<div class=\"title-row\"><h1>").Append(E(Title(definition.Name))).Append("</h1>");
        var hasStatus = c.Data.Header.Any(x => x.Name.Equals("status", StringComparison.OrdinalIgnoreCase));
        if (hasStatus)
        {
            Filler(c, $"<span class=\"tag\">{(c.EditMode ? "Rejected" : "Draft")}</span>");
        }

        html.Append("</div>");
        Alerts(c, controls);
        var fields = controls.Where(x => IsField(x.Kind)).ToList();
        html.Append("<section class=\"card\" aria-label=\"Form\"><h2>").Append(import ? "Upload" : "Basic information").Append("</h2><div class=\"form\">");
        foreach (var field in fields) Field(c, field, c.EditMode ? SampleFor(c, field) : null, inFilter: false);
        if (!import) FillerFields(c, fields, target: 8);
        else if (fields.Count == 0)
        {
            Filler(c, "<label class=\"field\"><span class=\"lbl\">Import file</span><span class=\"ctl\"><span class=\"ph\">Choose .xlsx file…</span><span class=\"more\">…</span></span></label>");
        }

        html.Append("</div></section>");
        Panels(c, controls);
        var tables = controls.Where(x => x.Kind == WireKind.Table).ToList();
        var lineColumns = ListColumns(c.Data.Lines, 7);
        foreach (var table in tables)
        {
            var fallback = import ? ListColumns(c.Data.Header, 7) : lineColumns;
            DataTable(c, table, null, ColumnsOf(c, table, fallback.Count > 0 ? fallback : ListColumns(c.Data.Header, 6)), [], import ? 4 : 3, pager: import, editable: !import);
        }

        if (tables.Count == 0 && lineColumns.Count > 0)
        {
            c.Filled = true;
            DataTable(c, null, "Lines", lineColumns, [], 3, pager: false, editable: true);
        }
        else if (tables.Count == 0 && definition.Name.Contains("Document", StringComparison.Ordinal))
        {
            c.Filled = true;
            DataTable(c, null, "Lines", GenericLineColumns(), [], 3, pager: false, editable: true);
        }
        else if (tables.Count == 0 && import)
        {
            c.Filled = true;
            var preview = ListColumns(c.Data.Header, 7);
            DataTable(c, null, "Preview", preview.Count > 0 ? preview : GenericListColumns(c.Entity), [], 4, pager: true, editable: false);
        }

        Dialogs(c, controls);
        Notes(c, controls);
        var buttons = controls.Where(x => x.Kind == WireKind.Button && !IsRowAction(x)).ToList();
        var rowActions = controls.Where(IsRowAction).ToList();
        html.Append("<footer class=\"foot\">");
        foreach (var action in rowActions) Button(html, action, primaryFirst: false);
        if (!buttons.Any(b => Regex.IsMatch(b.Name, @"^(Cancel|Back|Close)", RegexOptions.IgnoreCase))) Filler(c, "<span class=\"btn\">Cancel</span>");
        foreach (var button in buttons) Button(html, button, primaryFirst: true);
        if (!buttons.Any(b => Regex.IsMatch(b.Name, @"^(Save|Submit|Import|OK|Confirm|Calculate|Apply)", RegexOptions.IgnoreCase)))
        {
            Filler(c, import ? "<span class=\"btn primary\">Import</span>" : "<span class=\"btn primary\">Save</span>");
            if (hasStatus && !import) Filler(c, "<span class=\"btn\">Submit for approval</span>");
        }

        html.Append("</footer>");
    }

    private static void FillerFields(Canvas c, List<WireControl> fields, int target)
    {
        var taken = fields.Select(f => Norm(f.Name)).ToList();
        var count = fields.Count;
        var candidates = (c.Data.Header.Count > 0 ? ListColumns(c.Data.Header, 14) : GenericFormColumns(c.Entity)).Select(x => (Column: x, Generic: c.Data.Header.Count == 0)).ToList();
        candidates.AddRange(GenericFormColumns(c.Entity).Select(x => (Column: x, Generic: true)));
        foreach (var (column, generic) in candidates)
        {
            if (count >= Math.Max(target, fields.Count) || (generic && count >= 6)) break;
            var key = Norm(column.Label);
            if (taken.Any(t => t.Contains(key, StringComparison.Ordinal) || key.Contains(t, StringComparison.Ordinal))) continue;
            taken.Add(key);
            c.Filled = true;
            DataField(c, column);
            count++;
        }
    }

    // ---------- Detail ----------
    private static void DetailBody(Canvas c, InterfaceDefinition definition, IReadOnlyList<WireControl> controls)
    {
        var html = c.Html;
        var buttons = controls.Where(x => x.Kind == WireKind.Button && !IsRowAction(x)).ToList();
        html.Append("<div class=\"title-row\"><h1>").Append(E(Title(definition.Name))).Append(' ');
        Filler(c, "<span class=\"tag\">Active</span>");
        html.Append("</h1><div class=\"toolbar\">");
        Filler(c, "<span class=\"btn\">Back</span>");
        foreach (var button in buttons) Button(html, button, primaryFirst: true);
        if (buttons.Count == 0) Filler(c, "<span class=\"btn primary\">Edit</span>");
        html.Append("</div></div>");
        Alerts(c, controls);
        html.Append("<section class=\"card\" aria-label=\"Details\"><h2>Details</h2><dl>");
        foreach (var field in controls.Where(x => IsField(x.Kind) || x.Kind == WireKind.Label))
        {
            html.Append("<div").Append(Req(field)).Append("><dt>").Append(Badge(field)).Append(E(field.Name)).Append("</dt><dd>").Append(E(SampleFor(c, field))).Append("</dd></div>");
        }

        var taken = controls.Where(x => IsField(x.Kind) || x.Kind == WireKind.Label).Select(x => Norm(x.Name)).ToList();
        var header = c.Data.Header.Count > 0 ? ListColumns(c.Data.Header, 12) : GenericFormColumns(c.Entity);
        var shown = 0;
        foreach (var column in header)
        {
            var key = Norm(column.Label);
            if (shown >= 10 || taken.Any(t => t.Contains(key, StringComparison.Ordinal) || key.Contains(t, StringComparison.Ordinal))) continue;
            c.Filled = true;
            shown++;
            html.Append("<div><dt>").Append(E(column.Label)).Append("</dt><dd>").Append(E(WireframeSamples.Value(column, 0, c.Entity))).Append("</dd></div>");
        }

        html.Append("</dl></section>");
        foreach (var image in controls.Where(x => x.Kind == WireKind.Image))
        {
            html.Append("<section class=\"card\"").Append(Req(image)).Append('>').Append(Badge(image)).Append("<h2>").Append(E(image.Name)).Append("</h2><div class=\"gallery\">");
            for (var i = 0; i < 4; i++) html.Append("<span class=\"thumb\"><span class=\"image\"></span><span class=\"cap\">").Append(i == 0 ? "Main image" : $"Image {i + 1}").Append("</span></span>");
            html.Append("</div></section>");
        }

        foreach (var panel in controls.Where(x => x.Kind is WireKind.Panel or WireKind.Tag)) Panel(c, panel);
        var tables = controls.Where(x => x.Kind == WireKind.Table).ToList();
        var lines = ListColumns(c.Data.Lines, 7);
        foreach (var table in tables) DataTable(c, table, null, ColumnsOf(c, table, lines.Count > 0 ? lines : ListColumns(c.Data.Header, 6)), [], 3, pager: false, editable: false);
        if (tables.Count == 0)
        {
            c.Filled = true;
            DataTable(c, null, lines.Count > 0 ? "Lines" : "History", lines.Count > 0 ? lines : HistoryColumns(), [], 3, pager: false, editable: false);
        }

        var links = controls.Where(IsRowAction).ToList();
        if (links.Count > 0)
        {
            html.Append("<div class=\"links\">");
            foreach (var link in links) Button(html, link, primaryFirst: false);
            html.Append("</div>");
        }

        Dialogs(c, controls);
    }

    // ---------- Dialog ----------
    private static void DialogBody(Canvas c, InterfaceDefinition definition, IReadOnlyList<WireControl> controls)
    {
        var html = c.Html;
        html.Append("<div class=\"page-under\" aria-hidden=\"true\"><span class=\"bar w40\"></span><span class=\"bar w80\"></span><span class=\"bar w60\"></span></div>")
            .Append("<div class=\"backdrop\"><section class=\"modal\" aria-label=\"").Append(E(definition.Name)).Append("\"><div class=\"modal-head\"><h1>")
            .Append(E(Title(definition.Name))).Append("</h1><span class=\"close\" aria-hidden=\"true\">×</span></div>");
        Alerts(c, controls);
        var tables = controls.Where(x => x.Kind == WireKind.Table).ToList();
        var confirm = tables.Count == 0 && c.Data.Header.Count == 0 && Regex.IsMatch(definition.Name, @"Confirm|Prompt");
        var fields = controls.Where(x => IsField(x.Kind)).ToList();
        if (confirm)
        {
            Filler(c, "<p class=\"message\"><span class=\"icon\">?</span>Delete the selected record? This action cannot be undone.</p>");
            foreach (var field in fields) Field(c, field, null, inFilter: false);
        }
        else
        {
            html.Append("<div class=\"filters flat\">");
            foreach (var field in fields) Field(c, field, null, inFilter: true);
            if (fields.Count == 0) FillerFilters(c, 1);
            html.Append("<span class=\"btn primary\">Search</span></div>");
            var columns = ListColumns(c.Data.Header, 5);
            if (tables.Count == 0)
            {
                c.Filled = true;
                DataTable(c, null, null, columns.Count > 0 ? columns : GenericListColumns(c.Entity), [], 5, pager: true, editable: false, select: true);
            }

            foreach (var table in tables) DataTable(c, table, null, ColumnsOf(c, table, columns), [], 5, pager: true, editable: false, select: true);
        }

        Panels(c, controls);
        Notes(c, controls);
        var buttons = controls.Where(x => x.Kind is WireKind.Button or WireKind.Link).ToList();
        html.Append("<footer class=\"foot\">");
        if (!buttons.Any(b => Regex.IsMatch(b.Name, @"^(Cancel|Close)", RegexOptions.IgnoreCase))) Filler(c, "<span class=\"btn\">Cancel</span>");
        foreach (var button in buttons) Button(html, button, primaryFirst: true);
        if (!buttons.Any(b => Regex.IsMatch(b.Name, @"^(OK|Confirm|Select|Choose)", RegexOptions.IgnoreCase))) Filler(c, $"<span class=\"btn primary\">{(confirm ? "Confirm" : "OK")}</span>");
        html.Append("</footer></section></div>");
    }

    // ---------- Shared pieces ----------
    private static void Filler(Canvas c, string markup)
    {
        c.Filled = true;
        c.Html.Append(markup);
    }

    private static void Alerts(Canvas c, IReadOnlyList<WireControl> controls)
    {
        foreach (var alert in controls.Where(x => x.Kind == WireKind.Alert))
        {
            c.Html.Append("<div class=\"alert\"").Append(Req(alert)).Append('>').Append(Badge(alert)).Append("<span class=\"icon\">!</span>")
                .Append(E(alert.Name)).Append("</div>");
        }
    }

    private static void Panels(Canvas c, IReadOnlyList<WireControl> controls)
    {
        foreach (var panel in controls.Where(x => x.Kind is WireKind.Panel or WireKind.Image or WireKind.Tag)) Panel(c, panel);
    }

    private static void Panel(Canvas c, WireControl panel)
    {
        var html = c.Html;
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
            var terms = panel.Columns.Count > 0
                ? panel.Columns.Select(t => new WireColumn(Snake(t), t, string.Empty)).ToList()
                : (c.Data.Header.Count > 0 ? ListColumns(c.Data.Header, 4) : GenericFormColumns(c.Entity).Take(4).ToList());
            if (panel.Columns.Count == 0) c.Filled = true;
            html.Append("<dl>");
            for (var i = 0; i < terms.Count; i++)
            {
                html.Append("<div><dt>").Append(E(terms[i].Label)).Append("</dt><dd>").Append(E(WireframeSamples.Value(terms[i], i, c.Entity))).Append("</dd></div>");
            }

            html.Append("</dl>");
        }

        html.Append("</section>");
    }

    private static void Dialogs(Canvas c, IReadOnlyList<WireControl> controls)
    {
        foreach (var dialog in controls.Where(x => x.Kind == WireKind.Dialog))
        {
            c.Html.Append("<section class=\"card dialog\"").Append(Req(dialog)).Append('>').Append(Badge(dialog)).Append("<div class=\"modal-head small\"><h2>")
                .Append(E(dialog.Name)).Append("</h2><span class=\"close\" aria-hidden=\"true\">×</span></div><div class=\"filters flat\"><span class=\"ctl text\"><span class=\"ph\">Keyword</span></span><span class=\"btn primary\">Search</span></div>");
            var columns = dialog.Columns.Count > 0 ? dialog.Columns.Select(t => new WireColumn(Snake(t), t, string.Empty)).ToList() : GenericListColumns(EntityOf(dialog.Name));
            c.Filled = true;
            Grid(c, columns, [], 3, editable: false, select: true, entity: EntityOf(dialog.Name));
            c.Html.Append("<div class=\"foot\"><span class=\"btn\">Cancel</span><span class=\"btn primary\">OK</span></div></section>");
        }
    }

    private static void Notes(Canvas c, IReadOnlyList<WireControl> controls)
    {
        var labels = controls.Where(x => x.Kind == WireKind.Label).ToList();
        if (labels.Count == 0) return;
        c.Html.Append("<section class=\"notes\" aria-label=\"Messages and labels\">");
        foreach (var label in labels)
        {
            c.Html.Append("<p").Append(Req(label)).Append('>').Append(Badge(label)).Append(E(label.Name)).Append("</p>");
        }

        c.Html.Append("</section>");
    }

    private static void Field(Canvas c, WireControl field, string? value, bool inFilter)
    {
        var html = c.Html;
        var wide = field.Kind == WireKind.TextArea && !inFilter ? " wide" : string.Empty;
        html.Append("<label class=\"field").Append(wide).Append('"').Append(Req(field)).Append('>');
        if (field.Kind is WireKind.Checkbox or WireKind.Switch)
        {
            html.Append(Badge(field)).Append("<span class=\"").Append(field.Kind == WireKind.Checkbox ? "box on" : "switch on").Append("\"></span><span class=\"inline\">").Append(E(field.Name)).Append("</span></label>");
            return;
        }

        html.Append("<span class=\"lbl\">").Append(Badge(field)).Append(E(field.Name)).Append("</span>");
        Control(html, field.Kind, value);
        html.Append("</label>");
    }

    private static void DataField(Canvas c, WireColumn column)
    {
        var kind = KindOfColumn(column);
        var value = c.EditMode || column.Name.EndsWith("_no", StringComparison.OrdinalIgnoreCase) ? WireframeSamples.Value(column, 0, c.Entity) : null;
        if (!c.EditMode && column.Name.EndsWith("_no", StringComparison.OrdinalIgnoreCase)) value = "Auto-generated";
        if (!c.EditMode && column.Name.Equals("status", StringComparison.OrdinalIgnoreCase)) value = "Draft";
        var wide = kind == WireKind.TextArea ? " wide" : string.Empty;
        c.Html.Append("<label class=\"field").Append(wide).Append("\">");
        if (kind is WireKind.Checkbox)
        {
            c.Html.Append("<span class=\"box on\"></span><span class=\"inline\">").Append(E(column.Label)).Append("</span></label>");
            return;
        }

        c.Html.Append("<span class=\"lbl\">").Append(E(column.Label)).Append("</span>");
        Control(c.Html, kind, value);
        c.Html.Append("</label>");
    }

    private static void Control(StringBuilder html, WireKind kind, string? value)
    {
        var shown = value is null ? null : $"<span>{E(value)}</span>";
        html.Append(kind switch
        {
            WireKind.Select => $"<span class=\"ctl\">{shown ?? "<span class=\"ph\">Select</span>"}<span class=\"caret\">▾</span></span>",
            WireKind.Date => $"<span class=\"ctl\">{shown ?? "<span class=\"ph\">yyyy/mm/dd</span>"}<span class=\"cal\"></span></span>",
            WireKind.TextArea => $"<span class=\"ctl area\">{shown ?? string.Empty}</span>",
            WireKind.Picker => $"<span class=\"ctl\">{shown ?? "<span class=\"ph\">Choose…</span>"}<span class=\"more\">…</span></span>",
            _ => $"<span class=\"ctl\">{shown ?? string.Empty}</span>",
        });
    }

    private static WireKind KindOfColumn(WireColumn column)
    {
        var n = column.Name.ToLowerInvariant();
        if (column.DataType == "bit" || n.StartsWith("is_", StringComparison.Ordinal)) return WireKind.Checkbox;
        if (column.DataType is "date" or "datetime2" or "datetime" or "datetimeoffset") return WireKind.Date;
        if (n.Contains("remark", StringComparison.Ordinal) || n.Contains("description", StringComparison.Ordinal) || n.Contains("note", StringComparison.Ordinal)
            || n.Contains("address", StringComparison.Ordinal)) return WireKind.TextArea;
        if (n.Contains("customer", StringComparison.Ordinal) || n.Contains("supplier", StringComparison.Ordinal) || n == "item_id") return WireKind.Picker;
        if (n.EndsWith("_id", StringComparison.Ordinal) || n.Contains("status", StringComparison.Ordinal) || n.Contains("currency", StringComparison.Ordinal)
            || n.Contains("type", StringComparison.Ordinal) || n.Contains("kind", StringComparison.Ordinal) || n.EndsWith("_code", StringComparison.Ordinal) && !n.StartsWith("code", StringComparison.Ordinal)) return WireKind.Select;
        return WireKind.Input;
    }

    private static void DataTable(Canvas c, WireControl? control, string? title, IReadOnlyList<WireColumn> columns, IReadOnlyList<WireControl> actions,
        int rows, bool pager, bool editable, bool select = false)
    {
        var html = c.Html;
        html.Append("<section class=\"card table\"").Append(control is null ? string.Empty : Req(control)).Append('>');
        if (control is not null) html.Append(Badge(control));
        var heading = control?.Name ?? title;
        if (heading is not null || editable)
        {
            html.Append("<div class=\"table-head\"><h2>").Append(E(heading ?? "Lines")).Append("</h2>");
            if (editable)
            {
                Filler(c, "<span class=\"btn small\">+ Add line</span>");
            }

            html.Append("</div>");
        }

        Grid(c, columns, actions, rows, editable, select, c.Entity);
        if (pager)
        {
            c.Filled = true;
            html.Append("<div class=\"pager\"><span class=\"pg\">‹</span><span class=\"pg on\">1</span><span class=\"pg\">2</span><span class=\"pg\">›</span><span class=\"size\">20 / page ▾</span><span class=\"total\">Total 26 items</span></div>");
        }

        html.Append("</section>");
    }

    private static void Grid(Canvas c, IReadOnlyList<WireColumn> columns, IReadOnlyList<WireControl> actions, int rows, bool editable, bool select, string entity)
    {
        var html = c.Html;
        html.Append("<table><thead><tr>");
        if (select) html.Append("<th class=\"pick\"></th>");
        foreach (var column in columns) html.Append("<th").Append(IsNumeric(column) ? " class=\"num\"" : string.Empty).Append('>').Append(E(column.Label)).Append("</th>");
        if (actions.Count > 0 || editable) html.Append("<th>Actions</th>");
        html.Append("</tr></thead><tbody>");
        for (var row = 0; row < rows; row++)
        {
            html.Append("<tr").Append(select && row == 1 ? " class=\"picked\"" : string.Empty).Append('>');
            if (select) html.Append("<td class=\"pick\"><span class=\"radio").Append(row == 1 ? " on" : string.Empty).Append("\"></span></td>");
            for (var col = 0; col < columns.Count; col++)
            {
                var value = WireframeSamples.Value(columns[col], row, entity);
                var first = col == 0 && !editable && actions.Count > 0;
                html.Append("<td").Append(IsNumeric(columns[col]) ? " class=\"num\"" : string.Empty).Append('>');
                if (editable) html.Append("<span class=\"cell\">").Append(E(value)).Append("</span>");
                else if (first) html.Append("<span class=\"link\">").Append(E(value)).Append("</span>");
                else html.Append(E(value));
                html.Append("</td>");
            }

            if (actions.Count > 0)
            {
                html.Append("<td class=\"acts\">");
                foreach (var action in actions)
                {
                    var marked = row == 0 && action.Number > 0;
                    html.Append("<span class=\"link\"").Append(marked ? Req(action) : string.Empty).Append('>').Append(marked ? Badge(action) : string.Empty).Append(E(action.Name)).Append("</span>");
                }

                html.Append("</td>");
            }
            else if (editable)
            {
                html.Append("<td class=\"acts\"><span class=\"link\">Delete</span></td>");
            }

            html.Append("</tr>");
        }

        html.Append("</tbody></table>");
    }

    private static bool IsNumeric(WireColumn column) =>
        column.DataType is "decimal" or "numeric" or "money" || Regex.IsMatch(column.Name, "(amount|price|total|qty|quantity|balance|cost|limit)", RegexOptions.IgnoreCase);

    private static List<WireColumn> ColumnsOf(Canvas c, WireControl table, List<WireColumn> fallback)
    {
        if (table.Columns.Count > 0) return table.Columns.Select(t => new WireColumn(Snake(t), t, string.Empty)).ToList();
        if (fallback.Count > 0) return fallback;
        c.Filled = true;
        return GenericListColumns(c.Entity);
    }

    /// <summary>Most informative columns first: number/code, name, date, references, amounts, status.</summary>
    private static List<WireColumn> ListColumns(IReadOnlyList<WireColumn> columns, int max = 7)
    {
        static int Rank(WireColumn column)
        {
            var n = column.Name.ToLowerInvariant();
            if (n.Contains("source", StringComparison.Ordinal) || n.Contains("parent", StringComparison.Ordinal)) return 8;
            if (n.EndsWith("_no", StringComparison.Ordinal) || n is "code" or "line_no") return 0;
            if (n.Contains("name", StringComparison.Ordinal) || n.Contains("title", StringComparison.Ordinal)) return 1;
            if (n.Contains("date", StringComparison.Ordinal)) return 2;
            if (n.EndsWith("_id", StringComparison.Ordinal) && !n.Contains("source", StringComparison.Ordinal) && !n.Contains("parent", StringComparison.Ordinal)) return 3;
            if (Regex.IsMatch(n, "(amount|price|total|qty|quantity|balance|rate|limit)")) return 4;
            if (n.Contains("status", StringComparison.Ordinal)) return 6;
            if (n.EndsWith("_at", StringComparison.Ordinal) || n.Contains("source", StringComparison.Ordinal) || n.Contains("parent", StringComparison.Ordinal)) return 8;
            return 5;
        }

        var ranked = columns.Select((column, index) => (column, index, rank: Rank(column))).Where(x => x.rank < 8).OrderBy(x => x.rank).ThenBy(x => x.index).Take(max).ToList();
        var status = ranked.FirstOrDefault(x => x.rank == 6);
        if (status.column is null)
        {
            var found = columns.FirstOrDefault(x => x.Name.Equals("status", StringComparison.OrdinalIgnoreCase));
            if (found is not null && ranked.Count == max) ranked[^1] = (found, 0, 6);
        }

        return ranked.Select(x => x.column).ToList();
    }

    private static List<WireColumn> GenericListColumns(string entity) =>
    [
        new("code", "Code", "nvarchar"), new("name", "Name", "nvarchar"), new("category_id", "Category", "bigint"),
        new("updated_on", "Last updated", "date"), new("status", "Status", "nvarchar"),
    ];

    private static List<WireColumn> GenericFormColumns(string entity) =>
    [
        new("code", "Code", "nvarchar"), new("name", "Name", "nvarchar"), new("category_id", "Category", "bigint"), new("effective_date", "Effective date", "date"),
        new("is_active", "Active", "bit"), new("sort_order", "Sort order", "int"), new("remark", "Remark", "nvarchar"),
    ];

    private static List<WireColumn> GenericLineColumns() =>
    [
        new("line_no", "Line no.", "int"), new("item_id", "Item", "bigint"), new("uom_id", "UoM", "bigint"), new("quantity", "Quantity", "decimal"),
        new("unit_price", "Unit price", "decimal"), new("line_amount", "Amount", "decimal"),
    ];

    private static List<WireColumn> HistoryColumns() =>
    [
        new("changed_on", "Date", "datetime2"), new("user_id", "User", "bigint"), new("action_type", "Action", "nvarchar"), new("remark", "Remark", "nvarchar"),
    ];

    private static string SampleFor(Canvas c, WireControl field) =>
        WireframeSamples.Value(new WireColumn(Snake(field.Name), field.Name, field.Kind switch { WireKind.Date => "date", WireKind.Checkbox or WireKind.Switch => "bit", _ => string.Empty }), 0, c.Entity);

    private static string Snake(string label) => Regex.Replace(label.Trim().ToLowerInvariant(), @"[^a-z0-9]+", "_").Trim('_');

    private static string Norm(string label) => Regex.Replace(label.ToLowerInvariant().Replace(" id", string.Empty, StringComparison.Ordinal), "[^a-z0-9]", string.Empty);

    private static string Title(string interfaceName) => Regex.Replace(interfaceName, @"\s+Interface$", string.Empty);

    private static string Lower(string text) => text.Length == 0 ? "record" : char.ToLowerInvariant(text[0]) + text[1..];

    private static void Button(StringBuilder html, WireControl button, bool primaryFirst)
    {
        var css = button.Kind == WireKind.Link ? "link" : primaryFirst && IsPrimary(button.Name) ? "btn primary" : "btn";
        html.Append("<span class=\"").Append(css).Append('"').Append(Req(button)).Append('>').Append(Badge(button)).Append(E(button.Name)).Append("</span>");
    }

    private static bool IsPrimary(string name) =>
        Regex.IsMatch(name, @"^(New|Create|Add|Save|Submit|Login|Log in|Sign in|Confirm|Search|Query|Run|Post|Approve|OK|Issue|Import)\b", RegexOptions.IgnoreCase);

    private static void Legend(Canvas c, IReadOnlyList<InterfaceItem> items, WireframeKind kind, HashSet<int>? otherState = null)
    {
        var html = c.Html;
        html.Append("<section class=\"legend\" aria-label=\"Interface items\"><h2>Interface items (SRS 4.4)</h2>");
        if (c.Filled)
        {
            html.Append("<p class=\"std\">Unnumbered elements complete the standard ").Append(Lower(KindText(kind))).Append(" layout");
            if (c.Data.HeaderTable is not null)
            {
                html.Append("; fields, columns and sample values are taken from table <code>").Append(E(c.Data.HeaderTable)).Append("</code>");
                if (c.Data.LineTable is not null) html.Append(" and <code>").Append(E(c.Data.LineTable)).Append("</code>");
                html.Append(" (SRS 4.3)");
            }

            html.Append(". Sample values are illustrative.</p>");
        }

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
                .Append(E(item.Item)).Append("</strong> <small>").Append(E(item.Id)).Append("</small> — ").Append(E(EnglishOrPending(item.Purpose, item.Id)));
            if (otherState?.Contains(i + 1) == true) html.Append(" <em>(").Append(WireframeScreen.OtherState).Append(")</em>");
            html.Append("</li>");
        }

        html.Append("</ol></section>");
    }

    private static string Badge(WireControl control) => control.Number > 0 ? $"<span class=\"badge\">{control.Number}</span>" : string.Empty;

    private static string Req(WireControl control) => control.RequirementId.Length > 0 ? $" data-ref=\"{E(control.RequirementId)}\"" : string.Empty;

    private static string E(string value) => HtmlEncoder.Default.Encode(value);

    internal static string EnglishOrPending(string value, string id) =>
        value.Any(c => c is >= '\u3400' and <= '\u9fff')
            ? $"English purpose is pending for {id}."
            : value;

    /// <summary>Greyscale only: a prototype must not be mistaken for the real screens of SDS 4.2 (ADR-295).</summary>
    public const string Css =
        ".planned{margin:0 0 10px;padding:8px 12px;border:2px dashed #444444;background:#e2e2e2;font-weight:600}" +
        "*{box-sizing:border-box}body{margin:0;background:#f7f7f7;color:#282828;font:14px/1.45 'Segoe UI',Arial,sans-serif}" +
        ".app{min-height:100vh;display:flex}.side{width:220px;flex:none;background:#ffffff;border-right:1px solid #e8e8e8;padding:12px 12px 24px;display:flex;flex-direction:column;gap:2px}" +
        ".brand{display:flex;align-items:center;gap:10px;font-size:18px;font-weight:600;padding:4px 4px 14px}.mark{display:inline-flex;align-items:center;justify-content:center;width:32px;height:32px;border-radius:6px;background:#636363;color:#ffffff;font-weight:700}" +
        ".nav{display:flex;align-items:center;gap:10px;padding:10px 10px;border-radius:4px;color:#282828}.nav.open{color:#636363}.ico{width:16px;color:#747474;text-align:center}.chev{margin-left:auto;color:#747474;font-size:11px}" +
        ".nav.on{background:#ededed;font-weight:600}" +
        ".sub{display:block;padding:9px 10px 9px 36px;border-radius:4px;color:#404040}.sub.on{background:#eeeeee;color:#636363;border-right:3px solid #636363}" +
        ".main{flex:1;min-width:0;display:flex;flex-direction:column}.topbar{display:flex;align-items:center;gap:18px;height:56px;padding:0 20px;background:#ffffff;border-bottom:1px solid #e8e8e8;color:#404040}" +
        ".ham{font-size:16px;color:#545454}.crumb{flex:1;min-width:0;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;color:#747474;font-size:13px}.tb{flex:none;white-space:nowrap;font-size:13px}.tb.sel{border:1px solid #dbdbdb;border-radius:4px;padding:5px 26px 5px 10px;position:relative}.tb.sel::after{content:'';position:absolute;right:10px;top:12px;border:4px solid transparent;border-top-color:#747474}.tb.dot{width:16px;height:16px;border:2px solid #747474;border-radius:50%}" +
        ".content{flex:1;padding:18px 24px 32px;min-width:0}.wire{margin:0 0 10px;color:#939393;font-size:12px;letter-spacing:.02em}" +
        ".title-row{display:flex;align-items:center;justify-content:space-between;gap:16px;margin-bottom:14px}h1{font-size:20px;font-weight:600;margin:0}h2{font-size:15px;font-weight:600;margin:0 0 12px}" +
        ".toolbar,.foot,.links{display:flex;flex-wrap:wrap;gap:8px;align-items:center}.foot{justify-content:flex-end;margin-top:14px}.links{margin:10px 0}" +
        ".btn{display:inline-flex;align-items:center;gap:6px;height:32px;padding:0 15px;border:1px solid #d6d6d6;border-radius:4px;background:#ffffff;color:#282828;white-space:nowrap}" +
        ".btn.primary{background:#636363;border-color:#636363;color:#ffffff}.btn.small{height:26px;padding:0 10px;font-size:12.5px}.link{color:#636363;margin-right:12px;white-space:nowrap}" +
        ".filters{display:flex;flex-wrap:wrap;align-items:flex-end;gap:12px;margin-bottom:14px}.filters.flat{margin-bottom:12px}" +
        ".filters .field{width:210px}.filters .field.narrow{width:150px}.card{background:#ffffff;border:1px solid #e8e8e8;border-radius:6px;padding:16px 18px;margin-bottom:14px;position:relative}" +
        ".form{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:14px 28px}.field{display:flex;flex-direction:column;gap:5px;position:relative}.field.wide{grid-column:1/-1}" +
        ".lbl{display:flex;align-items:center;color:#404040;font-size:13px}.inline{display:inline-block;margin-left:8px}.field:has(.box),.field:has(.switch){flex-direction:row;align-items:center;padding-top:22px}" +
        ".ctl{display:flex;align-items:center;justify-content:space-between;gap:8px;height:32px;padding:0 10px;border:1px solid #d6d6d6;border-radius:4px;background:#ffffff;overflow:hidden;white-space:nowrap}" +
        ".ctl.area{height:64px;align-items:flex-start;padding-top:6px}.ph{color:#a8a8a8}.caret,.more{color:#747474}.cal{flex:none;width:14px;height:14px;border:2px solid #a3a3a3;border-radius:2px}" +
        ".box{width:16px;height:16px;border:1px solid #959595;border-radius:3px;background:#ffffff}.box.on{background:#636363;border-color:#636363}.switch{width:34px;height:18px;border-radius:9px;background:#c1c1c1}.switch.on{background:#636363}" +
        ".table-head{display:flex;align-items:center;justify-content:space-between}.table-head h2{margin-bottom:10px}" +
        "table{width:100%;border-collapse:collapse}th{background:#fbfbfb;text-align:left;font-weight:600;font-size:13px;color:#404040}th,td{padding:11px 12px;border-bottom:1px solid #f0f0f0;vertical-align:middle}" +
        "td{font-size:13px}.num{text-align:right}.acts{white-space:nowrap}.cell{display:block;border:1px solid #d6d6d6;border-radius:4px;padding:4px 8px;background:#ffffff}td.num .cell{text-align:right}" +
        ".pick{width:34px}.radio{display:inline-block;width:14px;height:14px;border:1px solid #959595;border-radius:50%}.radio.on{border:4px solid #636363}tr.picked td{background:#f5f5f5}" +
        ".pager{display:flex;align-items:center;gap:6px;margin-top:12px}.size{margin-left:8px;border:1px solid #dbdbdb;border-radius:4px;padding:3px 10px;font-size:12.5px}.total{margin-left:auto;color:#747474;font-size:12.5px}" +
        ".pg{display:inline-flex;align-items:center;justify-content:center;width:28px;height:28px;border:1px solid #dbdbdb;border-radius:4px}.pg.on{border-color:#636363;color:#636363}" +
        ".bar{display:inline-block;height:9px;border-radius:5px;background:#dedede}.w40{width:40%}.w60{width:60%}.w80{width:80%}" +
        ".alert{display:flex;align-items:center;gap:8px;background:#f8f8f8;border:1px solid #c7c7c7;border-radius:6px;padding:9px 12px;margin-bottom:12px;position:relative}" +
        ".icon{display:inline-flex;align-items:center;justify-content:center;width:18px;height:18px;border-radius:50%;background:#ababab;color:#ffffff;font-weight:700;font-size:12px;flex:none}" +
        "dl{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:10px 28px;margin:0}dl div{display:grid;grid-template-columns:160px 1fr;gap:8px}dt{color:#747474;display:flex;align-items:center}dd{margin:0}" +
        ".image{height:150px;border-radius:4px;background:repeating-linear-gradient(45deg,#f1f1f1,#f1f1f1 10px,#e6e6e6 10px,#e6e6e6 20px)}.tag{display:inline-block;padding:1px 9px;border-radius:10px;background:#eeeeee;color:#545454;font-size:12.5px;font-weight:400;vertical-align:middle}" +
        ".gallery{display:grid;grid-template-columns:repeat(4,1fr);gap:14px}.thumb{display:flex;flex-direction:column;gap:6px}.thumb .image{height:120px}.cap{color:#747474;font-size:12.5px}" +
        ".notes{margin:6px 0 0;color:#545454}.notes p{margin:4px 0;padding:6px 10px;border-left:3px solid #cbcbcb;background:#ffffff;position:relative}" +
        ".page-under{display:flex;flex-direction:column;gap:12px;padding:10px 0 18px}.page-under .bar{height:12px}" +
        ".backdrop{background:rgba(0,0,0,.35);padding:28px;border-radius:6px}.modal{max-width:900px;margin:0 auto;background:#ffffff;border-radius:8px;padding:0 20px 16px;box-shadow:0 8px 24px rgba(0,0,0,.2)}" +
        ".modal-head{display:flex;align-items:center;justify-content:space-between;padding:14px 0;margin-bottom:12px;border-bottom:1px solid #e8e8e8}.modal-head.small{padding:0 0 8px}.close{color:#747474;font-size:20px}" +
        ".message{display:flex;align-items:center;gap:10px;font-size:15px;margin:8px 0 16px}" +
        ".dialog{max-width:760px;box-shadow:0 6px 18px rgba(0,0,0,.12)}.dialog .ctl{width:260px}" +
        ".badge{display:inline-flex;align-items:center;justify-content:center;min-width:18px;height:18px;padding:0 4px;border-radius:9px;background:#111111;color:#ffffff;font-size:11px;font-weight:700;line-height:1;margin-right:6px;flex:none}" +
        ".card>.badge{position:absolute;top:-8px;left:-8px}.legend{margin-top:22px;padding-top:12px;border-top:1px dashed #c1c1c1;color:#404040;font-size:12.5px}.std{color:#5f5f5f;margin:0 0 8px}" +
        ".legend ol{list-style:none;margin:0;padding:0;columns:2;column-gap:28px}.legend li{break-inside:avoid;margin:0 0 6px}.legend small{color:#747474}.empty{color:#5f5f5f}";
}
