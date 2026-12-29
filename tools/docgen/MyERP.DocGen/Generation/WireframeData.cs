using System.Globalization;
using System.Text.RegularExpressions;
using MyERP.DocGen.Schema;
using MyERP.DocGen.Sources;

namespace MyERP.DocGen.Generation;

/// <summary>One business column shown in a wireframe (form field, table column or detail term).</summary>
public sealed record WireColumn(string Name, string Label, string DataType);

/// <summary>
/// Table columns behind one wireframe: the header table that best matches the interface (by related REQ_F and
/// name words) and its line table when one exists. Empty when no table matches or the schema is unavailable.
/// </summary>
public sealed record WireframeData(string? HeaderTable, IReadOnlyList<WireColumn> Header, string? LineTable, IReadOnlyList<WireColumn> Lines)
{
    public static readonly WireframeData Empty = new(null, [], null, []);
}

/// <summary>Finds the SRS 4.3 table for an interface and turns its real columns into labelled wireframe columns.</summary>
public static class WireframeDataResolver
{
    private static readonly HashSet<string> ActionWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "interface", "view", "create", "edit", "select", "maintenance", "management", "report", "page", "template", "the", "of", "and",
        "for", "data", "dialog", "box", "standard", "settings", "import", "issue", "revise", "details", "&", "/", "-",
    };

    private static readonly Dictionary<string, string[]> Synonyms = new(StringComparer.OrdinalIgnoreCase)
    {
        ["client"] = ["customer"],
        ["outbound"] = ["delivery"],
        ["product"] = ["item"],
        ["measurement"] = ["uom"],
        ["identity"] = ["user"],
        ["logo"] = ["image"],
        ["stamp"] = ["image"],
        ["inbox"] = ["instance"],
        ["trace"] = ["lot", "serial"],
        ["valuation"] = ["movement"],
        ["parameter"] = ["parameter"],
        ["print"] = ["parameter"],
        ["calculation"] = ["code"],
        ["write-off"] = ["settlement"],
        ["collection"] = ["collection", "receipt"],
        ["expense"] = ["payment"],
        ["income"] = ["collection"],
        ["whitelist"] = ["whitelist"],
    };

    private static readonly HashSet<string> HiddenColumns = new(StringComparer.OrdinalIgnoreCase)
    {
        "id", "company_id", "version", "row_version", "is_deleted", "deleted_at", "deleted_by", "created_by", "created_at", "updated_by",
        "updated_at", "tenant_id", "concurrency_stamp", "normalized_code", "normalized_name", "password_hash", "security_stamp", "custom_fields",
    };

    public static WireframeData Resolve(InterfaceDefinition definition, RequirementSet requirements, DatabaseSchema? schema)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(requirements);
        if (schema is null || !schema.IsAvailable) return WireframeData.Empty;

        var tables = schema.Tables.ToDictionary(t => t.Name, StringComparer.OrdinalIgnoreCase);
        var words = EntityWords(definition.Name);
        var related = definition.RelatedFunctions.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var prefixes = PrefixesOf(definition.Module);
        var select = definition.Name.StartsWith("Select ", StringComparison.Ordinal);
        TableSchema? best = null;
        var bestScore = 0;
        foreach (var ds in requirements.OrderedDataStructures)
        {
            if (!tables.TryGetValue(ds.TableName, out var table)) continue;
            var tokens = ds.TableName.Split('_', StringSplitOptions.RemoveEmptyEntries);
            var nameHits = words.Count(w => tokens.Skip(1).Contains(w, StringComparer.OrdinalIgnoreCase));
            var overlap = ds.RelatedFunctions.Count(related.Contains);
            if (nameHits == 0 && overlap == 0) continue;
            var score = select ? (overlap * 2) + (nameHits * 30) : (overlap * 10) + (nameHits * 6);
            if (prefixes.Contains(tokens[0])) score += 2;
            if (IsAuxiliary(tokens)) score -= 12;
            if (nameHits > 0) score -= (tokens.Length - 1 - nameHits) * (select ? 4 : 2);
            if (score > bestScore)
            {
                bestScore = score;
                best = table;
            }
        }

        if (best is null) return WireframeData.Empty;
        TableSchema? line = null;
        foreach (var candidate in new[] { best.Name + "_line", best.Name + "_step", best.Name + "_contact", best.Name + "_value" })
        {
            if (tables.TryGetValue(candidate, out var found))
            {
                line = found;
                break;
            }
        }

        return new WireframeData(best.Name, Visible(best), line?.Name, line is null ? [] : Visible(line).Where(c => !IsParentKey(c, best.Name)).ToList());
    }

    /// <summary>Visible business columns, technical and audit columns removed.</summary>
    public static IReadOnlyList<WireColumn> Visible(TableSchema table)
    {
        ArgumentNullException.ThrowIfNull(table);
        return table.Columns
            .Where(c => !HiddenColumns.Contains(c.Name) && !c.Name.EndsWith("_json", StringComparison.OrdinalIgnoreCase)
                && !c.Name.EndsWith("_hash", StringComparison.OrdinalIgnoreCase) && !c.Name.EndsWith("_digest", StringComparison.OrdinalIgnoreCase)
                && !c.Name.EndsWith("_sha256", StringComparison.OrdinalIgnoreCase) && !c.Name.StartsWith("normalized_", StringComparison.OrdinalIgnoreCase)
                && !c.DataType.Equals("varbinary", StringComparison.OrdinalIgnoreCase) && !c.DataType.Equals("rowversion", StringComparison.OrdinalIgnoreCase)
                && !c.DataType.Equals("timestamp", StringComparison.OrdinalIgnoreCase))
            .Select(c => new WireColumn(c.Name, Label(c.Name), c.DataType.ToLowerInvariant()))
            .ToList();
    }

    private static bool IsParentKey(WireColumn column, string headerTable)
    {
        var entity = headerTable[(headerTable.IndexOf('_', StringComparison.Ordinal) + 1)..];
        var stem = column.Name.EndsWith("_id", StringComparison.OrdinalIgnoreCase) ? column.Name[..^3] : null;
        return stem is not null && stem.Length > 2 && (entity.Equals(stem, StringComparison.OrdinalIgnoreCase) || entity.EndsWith("_" + stem, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsAuxiliary(string[] tokens) =>
        tokens[^1] is "line" or "manifest" or "source" or "key" or "claim" or "tracking" or "row" or "sequence" or "allocation" or "resolution" or "award" or "invitation";

    private static HashSet<string> PrefixesOf(int module) => ModuleCatalog.NameOf(module) switch
    {
        "Sales" => ["sal"],
        "Purchase" => ["pur"],
        "Inventory" => ["inv"],
        "Accounting" => ["ar", "ap", "gl", "fi", "fa"],
        "Settings" => ["md", "sys"],
        "User" => ["sys"],
        _ => [],
    };

    internal static List<string> EntityWords(string interfaceName)
    {
        var words = new List<string>();
        foreach (var raw in interfaceName.ToLowerInvariant().Split([' ', '/', '(', ')'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (ActionWords.Contains(raw)) continue;
            if (Synonyms.TryGetValue(raw, out var mapped)) words.AddRange(mapped);
            else words.Add(raw.TrimEnd('s').Length > 2 && raw.EndsWith("ies", StringComparison.Ordinal) ? raw[..^3] + "y" : raw);
        }

        return words.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>snake_case column name to a sentence-case label ("customer_id" becomes "Customer").</summary>
    public static string Label(string column)
    {
        var name = column;
        if (name.EndsWith("_id", StringComparison.OrdinalIgnoreCase) && name.Length > 3) name = name[..^3];
        var words = name.Split('_', StringSplitOptions.RemoveEmptyEntries).Select(w => w switch
        {
            "no" => "no.",
            "uom" => "UoM",
            "ip" => "IP",
            "gl" => "GL",
            "ar" => "AR",
            "ap" => "AP",
            "url" => "URL",
            "qty" => "quantity",
            _ => w,
        }).ToList();
        if (words.Count == 0) return column;
        var text = string.Join(' ', words);
        return char.ToUpper(text[0], CultureInfo.InvariantCulture) + text[1..];
    }
}

/// <summary>Deterministic English sample values for wireframe tables and forms, chosen from the column name and type.</summary>
public static class WireframeSamples
{
    private static readonly string[] Customers = ["C0001 · Northwind Retail Ltd.", "C0003 · Summit Construction Co.", "C0005 · Pacific Industrial Supply", "C0008 · Metro DIY Stores", "C0010 · Sunrise Furniture Works"];
    private static readonly string[] Suppliers = ["S0001 · Harbor Steel Supply", "S0002 · Eastern Fasteners Inc.", "S0004 · Pioneer Packaging Co.", "S0006 · Delta Electric Parts", "S0007 · Coastal Timber Trading"];
    private static readonly string[] Items = ["ITM-001 · Steel Bracket 40 mm", "ITM-004 · Hex Bolt M8", "ITM-007 · Oak Shelf Board", "ITM-009 · LED Panel 600", "ITM-012 · Cable Tie Pack"];
    private static readonly string[] Warehouses = ["WH01 · Main Warehouse", "WH02 · North Depot", "WH03 · Returns Store", "WH01 · Main Warehouse", "WH04 · Transit Store"];
    private static readonly string[] Accounts = ["BANK01 · Operating Account", "BANK02 · Payroll Account", "CASH01 · Petty Cash", "BANK01 · Operating Account", "CASH02 · Branch Cash"];
    private static readonly string[] Statuses = ["Draft", "Pending", "Approved", "Posted", "Rejected"];
    private static readonly string[] Names = ["Standard", "Wholesale", "Retail", "Project", "Export"];
    private static readonly string[] Remarks = ["Monthly settlement", "Urgent order", "Partial delivery", "Year-end review", "Replacement stock"];
    private static readonly string[] Users = ["admin", "j.chen", "m.wang", "l.huang", "k.lin"];

    public static string Value(WireColumn column, int row, string entity)
    {
        ArgumentNullException.ThrowIfNull(column);
        var r = ((row % 5) + 5) % 5;
        var n = column.Name.ToLowerInvariant();
        var type = column.DataType;
        string Pick(string[] values) => values[r];
        if (n.Contains("customer", StringComparison.Ordinal) || n.Contains("client", StringComparison.Ordinal)) return n.Contains("category", StringComparison.Ordinal) ? Pick(["CC01 · Retail", "CC02 · Wholesale", "CC03 · Project", "CC01 · Retail", "CC04 · Export"]) : Pick(Customers);
        if (n.Contains("supplier", StringComparison.Ordinal) || n.Contains("vendor", StringComparison.Ordinal)) return n.Contains("category", StringComparison.Ordinal) ? Pick(["SC01 · Raw material", "SC02 · Packaging", "SC03 · Services", "SC01 · Raw material", "SC04 · Logistics"]) : Pick(Suppliers);
        if (n is "item_id" or "item" or "product_id" || n.EndsWith("_item_id", StringComparison.Ordinal)) return Pick(Items);
        if (n.Contains("warehouse", StringComparison.Ordinal)) return Pick(Warehouses);
        if (n.Contains("location", StringComparison.Ordinal)) return Pick(["A-01-01", "A-01-02", "B-02-01", "B-03-04", "C-01-01"]);
        if (n.Contains("fund_account", StringComparison.Ordinal) || n.Contains("bank_account", StringComparison.Ordinal)) return Pick(Accounts);
        if (n.Contains("account", StringComparison.Ordinal) && (n.Contains("code", StringComparison.Ordinal) || n.EndsWith("_id", StringComparison.Ordinal))) return Pick(["1101 · Cash", "1102 · Bank deposits", "1131 · Accounts receivable", "2131 · Accounts payable", "4101 · Sales revenue"]);
        if (n.Contains("currency", StringComparison.Ordinal)) return Pick(["MYR", "MYR", "USD", "MYR", "SGD"]);
        if (n.Contains("price", StringComparison.Ordinal) || n.Contains("amount", StringComparison.Ordinal)) return Pick(["1,250.00", "86.50", "432.00", "2,980.00", "15.75"]);
        if (n.Contains("item", StringComparison.Ordinal) && n.Contains("name", StringComparison.Ordinal)) return Pick(Items)[(Pick(Items).IndexOf(" · ", StringComparison.Ordinal) + 3)..];
        if (n.Contains("bank", StringComparison.Ordinal) && !n.Contains("reference", StringComparison.Ordinal)) return Pick(["Harbour Commercial Bank", "Pacific Trust Bank", "Straits Merchant Bank", "Harbour Commercial Bank", "Peninsula Savings Bank"]);
        if (n.Contains("company", StringComparison.Ordinal)) return Pick(["Acme Trading Sdn. Bhd.", "Acme Trading (HK) Ltd.", "Acme Trading Sdn. Bhd.", "Acme Trading (HK) Ltd.", "Acme Trading Sdn. Bhd."]);
        if (n.Contains("direction", StringComparison.Ordinal)) return Pick(["Income", "Expense", "Income", "Expense", "Income"]);
        if (n.Contains("uom", StringComparison.Ordinal) || n.Contains("unit", StringComparison.Ordinal)) return Pick(["PCS", "BOX", "KG", "PCS", "SET"]);
        if (n.Contains("status", StringComparison.Ordinal) || n == "state") return Pick(Statuses);
        if (n.Contains("email", StringComparison.Ordinal)) return Pick(["sales@northwind.example", "ap@harbor.example", "info@summit.example", "ops@metro.example", "buyer@pacific.example"]);
        if (n.Contains("phone", StringComparison.Ordinal) || n.Contains("mobile", StringComparison.Ordinal) || n.Contains("fax", StringComparison.Ordinal)) return Pick(["+60 3 2345 6701", "+60 3 2345 6702", "+60 4 6233 8810", "+852 2811 3300", "+60 7 5311 2200"]);
        if ((n.StartsWith("ip", StringComparison.Ordinal) || n.Contains("_ip", StringComparison.Ordinal)) && (n.Contains("address", StringComparison.Ordinal) || n.Contains("cidr", StringComparison.Ordinal) || n.Contains("range", StringComparison.Ordinal))) return Pick(["10.0.0.0/24", "192.168.1.10", "203.0.113.5", "10.1.2.0/24", "198.51.100.7"]);
        if (n.Contains("address", StringComparison.Ordinal)) return Pick(["12 Jalan Ampang, Kuala Lumpur", "88 Lebuh Pantai, Penang", "5 Jalan Industri, Johor Bahru", "21 Queen's Road, Hong Kong", "7 Jalan Tasik, Shah Alam"]);
        if (n.Contains("user", StringComparison.Ordinal) || n.EndsWith("_by", StringComparison.Ordinal) || n.Contains("approver", StringComparison.Ordinal) || n.Contains("delegate", StringComparison.Ordinal)) return Pick(Users);
        if (n.Contains("contact", StringComparison.Ordinal) || n.Contains("person", StringComparison.Ordinal)) return Pick(["Grace Lin", "David Chen", "Amy Wu", "Kevin Ho", "Lisa Tsai"]);
        if (n.Contains("tax", StringComparison.Ordinal) && !IsNumber(type)) return Pick(["VAT5 · Output VAT 5%", "VAT5 · Output VAT 5%", "ZERO · Zero rated", "EXEMPT · Exempt", "VAT5 · Output VAT 5%"]);
        if (n.Contains("payment_term", StringComparison.Ordinal) || n.Contains("term", StringComparison.Ordinal) && n.EndsWith("_id", StringComparison.Ordinal)) return Pick(["NET30 · Net 30 days", "NET60 · Net 60 days", "COD · Cash on delivery", "NET30 · Net 30 days", "EOM · End of month"]);
        if (n.Contains("method", StringComparison.Ordinal)) return Pick(["TT · Telegraphic transfer", "CHK · Cheque", "CASH · Cash", "TT · Telegraphic transfer", "CARD · Credit card"]);
        if (n.Contains("category", StringComparison.Ordinal) || n.Contains("brand", StringComparison.Ordinal) || n.Contains("class", StringComparison.Ordinal) || n.Contains("type", StringComparison.Ordinal) || n.Contains("kind", StringComparison.Ordinal)) return Pick(Names);
        if (n.Contains("role", StringComparison.Ordinal)) return Pick(["Sales clerk", "Buyer", "Accountant", "Warehouse keeper", "Administrator"]);
        if (n.Contains("lot", StringComparison.Ordinal)) return Pick(["LOT-2612-01", "LOT-2612-02", "LOT-2611-07", "LOT-2612-05", "LOT-2610-03"]);
        if (n.Contains("file", StringComparison.Ordinal) || n.Contains("upload", StringComparison.Ordinal) || n.Contains("image", StringComparison.Ordinal) || n.Contains("logo", StringComparison.Ordinal)) return Pick(["steel-bracket-40mm.png", "hex-bolt-m8.png", "oak-shelf-board.jpg", "led-panel-600.png", "cable-tie-pack.jpg"]);
        if (n.Contains("attribute", StringComparison.Ordinal)) return Pick(["Colour: Silver", "Material: Steel", "Finish: Matte", "Size: 40 mm", "Grade: A"]);
        if (n.Contains("primary", StringComparison.Ordinal) || n.Contains("active", StringComparison.Ordinal) || n.Contains("enabled", StringComparison.Ordinal) || n.Contains("only", StringComparison.Ordinal)) return r % 3 == 2 ? "No" : "Yes";
        if (n.Contains("serial", StringComparison.Ordinal)) return Pick(["SN-100231", "SN-100232", "SN-100245", "SN-100260", "SN-100271"]);
        if (n.Contains("reference", StringComparison.Ordinal) || n.EndsWith("_ref", StringComparison.Ordinal)) return Pick(["TT-261208-C0001", "TT-261211-C0003", "CHK-004512", "TT-261217-C0005", "TT-261219-C0008"]);
        if (n.Contains("source", StringComparison.Ordinal) && n.EndsWith("_id", StringComparison.Ordinal)) return Pick(["SO2026120001", "SO2026120002", "SO2026120004", "SO2026120005", "SO2026120007"]);
        if (n is "document_no" or "doc_no" or "number" || n.EndsWith("_no", StringComparison.Ordinal) && !n.Contains("line", StringComparison.Ordinal)) return DocumentNo(entity, r);
        if (n.EndsWith("line_no", StringComparison.Ordinal) || n is "line_number" or "sequence" or "seq" or "step_no" or "sort_order" or "level") return (r + 1).ToString(CultureInfo.InvariantCulture);
        if (n == "code" || n.EndsWith("_code", StringComparison.Ordinal)) return CodeOf(entity, r);
        if (type is "date" or "datetime" or "datetime2" or "datetimeoffset" || n.Contains("date", StringComparison.Ordinal) || n.EndsWith("_at", StringComparison.Ordinal) || n.EndsWith("_on", StringComparison.Ordinal))
        {
            var later = Regex.IsMatch(n, "(end|expir|due|until|_to$|^to$|^to_)") ? 7 : 0;
            var date = $"2026-12-{(4 + (r * 4) + later).ToString("00", CultureInfo.InvariantCulture)}";
            return type is "datetime" or "datetime2" or "datetimeoffset" ? date + $" {(9 + r).ToString("00", CultureInfo.InvariantCulture)}:{(r * 11).ToString("00", CultureInfo.InvariantCulture)}" : date;
        }

        if (type == "bit" || n.StartsWith("is_", StringComparison.Ordinal) || n.StartsWith("has_", StringComparison.Ordinal) || n.StartsWith("allow", StringComparison.Ordinal)) return r % 3 == 2 ? "No" : "Yes";
        if (n.Contains("rate", StringComparison.Ordinal) || n.Contains("percent", StringComparison.Ordinal) || n.Contains("ratio", StringComparison.Ordinal)) return Pick(["5%", "5%", "0%", "10%", "2.5%"]);
        if (n.Contains("qty", StringComparison.Ordinal) || n.Contains("quantity", StringComparison.Ordinal) || n.Contains("factor", StringComparison.Ordinal)) return Pick(["120", "48", "300", "15", "60"]);
        if (n.Contains("day", StringComparison.Ordinal) || n.Contains("count", StringComparison.Ordinal)) return Pick(["30", "60", "0", "30", "45"]);
        if (n.Contains("width", StringComparison.Ordinal) || n.Contains("height", StringComparison.Ordinal)) return Pick(["800", "1200", "600", "800", "1024"]);
        if (n.Contains("size", StringComparison.Ordinal) || n.Contains("bytes", StringComparison.Ordinal)) return Pick(["245,760", "118,402", "96,315", "310,044", "52,880"]);
        if (type is "int" or "bigint" or "smallint" or "tinyint" && !n.EndsWith("_id", StringComparison.Ordinal) && !Regex.IsMatch(n, "(amount|price|total|cost|limit|balance)")) return Pick(["12", "48", "300", "15", "60"]);
        if (IsNumber(type) || n.Contains("amount", StringComparison.Ordinal) || n.Contains("price", StringComparison.Ordinal) || n.Contains("total", StringComparison.Ordinal) || n.Contains("cost", StringComparison.Ordinal) || n.Contains("limit", StringComparison.Ordinal) || n.Contains("balance", StringComparison.Ordinal))
        {
            return n.EndsWith("_id", StringComparison.Ordinal) ? DocumentNo(column.Label, r) : Pick(["31,369.00", "16,918.00", "10,469.00", "23,213.40", "25,000.00"]);
        }

        if (n.Contains("remark", StringComparison.Ordinal) || n.Contains("note", StringComparison.Ordinal) || n.Contains("description", StringComparison.Ordinal) || n.Contains("reason", StringComparison.Ordinal) || n.Contains("comment", StringComparison.Ordinal)) return Pick(Remarks);
        if (n.Contains("name", StringComparison.Ordinal) || n.Contains("title", StringComparison.Ordinal)) return $"{Pick(Names)} {entity}".Trim();
        if (n.EndsWith("_id", StringComparison.Ordinal)) return DocumentNo(column.Label, r);
        return type is "int" or "bigint" or "smallint" or "tinyint" ? Pick(["12", "48", "300", "15", "60"]) : Pick(Names);
    }

    private static bool IsNumber(string type) => type is "decimal" or "numeric" or "int" or "bigint" or "smallint" or "tinyint" or "money";

    private static string DocumentNo(string entity, int r)
    {
        var prefix = Initials(entity, 2);
        return $"{prefix}2026120{(r * 2 + 1).ToString("000", CultureInfo.InvariantCulture)}";
    }

    private static string CodeOf(string entity, int r) => $"{Initials(entity, 3)}{(r + 1).ToString("00", CultureInfo.InvariantCulture)}";

    private static string Initials(string entity, int max)
    {
        var words = entity.Split([' ', '_', '-'], StringSplitOptions.RemoveEmptyEntries);
        var initials = string.Concat(words.Take(max).Select(w => char.ToUpperInvariant(w[0])));
        return initials.Length == 0 ? "DOC" : initials;
    }
}
