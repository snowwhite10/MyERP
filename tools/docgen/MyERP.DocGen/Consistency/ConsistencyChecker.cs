using System.Text.RegularExpressions;
using MyERP.DocGen.Generation;
using MyERP.DocGen.Schema;
using MyERP.DocGen.Sources;
using MyERP.DocGen.Word;

namespace MyERP.DocGen.Consistency;

/// <summary>一致性檢查的輸入：來源、資料庫結構，以及剛產生的兩份文件大綱。</summary>
public sealed record ConsistencyInput(
    RequirementSet Requirements,
    DatabaseSchema Schema,
    DocumentResult Srs,
    DocumentResult Sds,
    IReadOnlyList<OutlineEntry>? ReferenceSrs = null,
    IReadOnlyList<OutlineEntry>? ReferenceSds = null);

/// <summary>
/// MASTER_PROMPT 15.8 的一致性檢查：ID 唯一、追溯完整、三處介面清單一致、表清單與資料庫一致、
/// BlueWhale 基線對照、章節結構與 BlueWhale 一致。Error 令 docgen 以非 0 結束。
/// </summary>
public static partial class ConsistencyChecker
{
    private static bool IsParityDone(string status) =>
        status == "完成" || status.StartsWith("完成（", StringComparison.Ordinal) || status == "WONT_DO";

    public static IReadOnlyList<SourceIssue> Check(ConsistencyInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var set = input.Requirements;
        var issues = new List<SourceIssue>(set.Issues);

        CheckDuplicates(issues, set);
        CheckModules(issues, set);
        CheckReferences(issues, set);
        CheckCoverage(issues, set);
        CheckInterfaceOrder(issues, input.Srs.Outline, input.Sds.Outline);
        CheckHeadingSequence(issues, "SRS", input.Srs.Outline);
        CheckHeadingSequence(issues, "SDS", input.Sds.Outline);
        CheckModuleSections(issues, input.Srs.Outline, input.Sds.Outline);
        CheckOutline(issues, "OUTLINE_SRS", ReferenceOutline.Srs, input.Srs.Outline, IssueSeverity.Error);
        CheckOutline(issues, "OUTLINE_SDS", ReferenceOutline.Sds, input.Sds.Outline, IssueSeverity.Error);
        if (input.ReferenceSrs is not null)
        {
            CheckOutline(issues, "REFERENCE_DRIFT_SRS", input.ReferenceSrs, ReferenceOutline.Srs, IssueSeverity.Warning);
        }

        if (input.ReferenceSds is not null)
        {
            CheckOutline(issues, "REFERENCE_DRIFT_SDS", input.ReferenceSds, ReferenceOutline.Sds, IssueSeverity.Warning);
        }

        CheckSchema(issues, set, input.Schema);
        CheckParity(issues, set);
        CheckMissingSources(issues, input.Srs);
        CheckMissingSources(issues, input.Sds);
        return issues;
    }

    private static void CheckDuplicates(List<SourceIssue> issues, RequirementSet set)
    {
        Duplicates(issues, "functional requirement ID", set.Functional.Select(f => (f.Id, f.Location)));
        Duplicates(issues, "non-functional requirement ID", set.NonFunctional.Select(n => (n.Id, n.Location)));
        Duplicates(issues, "data structure requirement ID", set.DataStructures.Select(d => (d.Id, d.Location)));
        Duplicates(issues, "data structure table name", set.DataStructures.Select(d => (d.TableName.ToUpperInvariant(), d.Location)));
        Duplicates(issues, "interface number", set.Interfaces.Select(i => (i.Key, i.Location)));
        Duplicates(issues, "interface item ID", set.InterfaceItems.Select(i => (i.Id, i.Location)));
        Duplicates(issues, "sub-function number", set.SubFunctions.Select(s => ($"{s.Module}.{s.Number}", s.Location)));
        Duplicates(issues, "test case ID", set.TestCases.Select(t => (t.Id, t.Location)));
    }

    private static void Duplicates(List<SourceIssue> issues, string kind, IEnumerable<(string Key, SourceLocation Location)> items)
    {
        foreach (var group in items.GroupBy(i => i.Key, StringComparer.Ordinal).Where(g => g.Count() > 1))
        {
            var locations = group.Select(g => g.Location).ToList();
            issues.Add(new SourceIssue(
                IssueSeverity.Error,
                "DUPLICATE_ID",
                $"Duplicate {kind} '{group.Key}' ({locations.Count} occurrences: {string.Join("; ", locations.Skip(1))}).",
                locations[0]));
        }
    }

    private static void CheckModules(List<SourceIssue> issues, RequirementSet set)
    {
        var used = set.Functional.Select(f => (f.Module, f.Id, f.Location))
            .Concat(set.Interfaces.Select(i => (i.Module, Id: i.Key, i.Location)))
            .Concat(set.InterfaceItems.Select(i => (i.Module, i.Id, i.Location)));
        foreach (var (module, id, location) in used.Where(u => ModuleCatalog.Find(u.Module) is null))
        {
            issues.Add(new SourceIssue(IssueSeverity.Error, "UNKNOWN_MODULE", $"'{id}' uses SRS module {module}, which is not in the module catalog (MASTER_PROMPT 15.1).", location));
        }

        // A missing name would be printed as "Function N" in SRS 4.1.1 (ADR-297).
        foreach (var f in set.Functional.Where(f => !set.SubFunctions.Any(s => s.Module == f.Module && s.Number == f.SubFunction))
                     .GroupBy(f => (f.Module, f.SubFunction)).Select(g => g.First()))
        {
            issues.Add(new SourceIssue(IssueSeverity.Error, "MISSING_SUBFUNCTION", $"'{f.Id}' has no sub-function name for {f.Module}.{f.SubFunction} (add a 'Sub-function No. | Sub-function' table).", f.Location));
        }

        CheckNumbering(issues, set);

        // SRS 4.1, 4.4, 4.5 and SDS 4.2 must list the same modules in the same order (ADR-297).
        var withFunctions = set.Functional.Select(f => f.Module).ToHashSet();
        var withInterfaces = set.Interfaces.Select(i => i.Module).ToHashSet();
        foreach (var module in withFunctions.Except(withInterfaces).Order())
        {
            var first = set.Functional.First(f => f.Module == module);
            issues.Add(new SourceIssue(IssueSeverity.Error, "MODULE_SECTION_MISMATCH", $"Module {module} {ModuleCatalog.NameOf(module)} has functional requirements but no interfaces, so SRS 4.1 and SRS 4.4/4.5/SDS 4.2 would list different modules (define its interfaces, planned ones in planned-interfaces.md).", first.Location));
        }

        foreach (var module in withInterfaces.Except(withFunctions).Order())
        {
            var first = set.Interfaces.First(i => i.Module == module);
            issues.Add(new SourceIssue(IssueSeverity.Error, "MODULE_SECTION_MISMATCH", $"Module {module} {ModuleCatalog.NameOf(module)} has interfaces but no functional requirements.", first.Location));
        }
    }

    [GeneratedRegex(@"^(\d+(?:\.\d+)*)\s+(.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex NumberedHeading();

    [GeneratedRegex(@"^(?:Function|Module|Interface|Sub-function)\s+\d+$", RegexOptions.CultureInvariant)]
    private static partial Regex PlaceholderName();

    /// <summary>
    /// Headings of one document must be numbered in sequence: the depth of the number equals the heading level, and each
    /// heading continues its parent (1.6 → 1.7, 4.1.1.5.7 → 4.1.1.5.8, 4.4.1.2.17 → 4.4.1.3). Placeholder titles such as
    /// "Function 3" are errors too (third-party review checklist, ADR-297).
    /// </summary>
    private static void CheckHeadingSequence(List<SourceIssue> issues, string document, IReadOnlyList<OutlineEntry> outline)
    {
        var previous = new List<int>();
        foreach (var entry in outline)
        {
            var match = NumberedHeading().Match(entry.Text);
            if (!match.Success)
            {
                continue;
            }

            var numbers = match.Groups[1].Value.Split('.').Select(int.Parse).ToList();
            if (PlaceholderName().IsMatch(match.Groups[2].Value.Trim()))
            {
                issues.Add(new SourceIssue(IssueSeverity.Error, "HEADING_PLACEHOLDER", $"{document} heading '{entry.Text}' has a placeholder title instead of a real name."));
            }

            if (numbers.Count != entry.Level)
            {
                issues.Add(new SourceIssue(IssueSeverity.Error, "HEADING_LEVEL", $"{document} heading '{entry.Text}' is level {entry.Level} but its number has {numbers.Count} part(s)."));
            }

            List<int> expected;
            if (numbers.Count <= previous.Count)
            {
                expected = previous.Take(numbers.Count - 1).Append(previous[numbers.Count - 1] + 1).ToList();
            }
            else
            {
                expected = previous.Concat(Enumerable.Repeat(1, numbers.Count - previous.Count)).ToList();
            }

            if (!expected.SequenceEqual(numbers))
            {
                issues.Add(new SourceIssue(IssueSeverity.Error, "HEADING_SEQUENCE", $"{document} heading '{entry.Text}' should be numbered {string.Join('.', expected)} (headings must not skip numbers)."));
            }

            previous = numbers;
        }
    }

    /// <summary>
    /// SRS 4.1.1 (functional requirements), 4.4.1, 4.5.1 and SDS 4.2.1 must name the same modules in the same order, and
    /// the three interface chapters the same interfaces (third-party review checklist item 11, ADR-297).
    /// </summary>
    private static void CheckModuleSections(List<SourceIssue> issues, IReadOnlyList<OutlineEntry> srs, IReadOnlyList<OutlineEntry> sds)
    {
        static List<string> Modules(IReadOnlyList<OutlineEntry> outline, string prefix) => outline
            .Where(e => e.Level == 4 && e.Text.StartsWith(prefix + ".", StringComparison.Ordinal))
            .Select(e => e.Text[(prefix.Length + 1)..])
            .Select(t => t.EndsWith(" Module", StringComparison.Ordinal) ? t[..^" Module".Length] : t)
            .ToList();

        var functional = Modules(srs, "4.1.1");
        foreach (var (name, other) in new[] { ("SRS 4.4.1", Modules(srs, "4.4.1")), ("SRS 4.5.1", Modules(srs, "4.5.1")), ("SDS 4.2.1", Modules(sds, "4.2.1")) })
        {
            if (!functional.SequenceEqual(other, StringComparer.Ordinal))
            {
                issues.Add(new SourceIssue(IssueSeverity.Error, "MODULE_SECTION_MISMATCH",
                    $"SRS 4.1.1 lists modules [{string.Join(", ", functional)}] but {name} lists [{string.Join(", ", other)}]; all four chapters must list the same modules in the same order."));
            }
        }
    }

    /// <summary>
    /// Every numbering level must run 1, 2, 3 … without gaps (ADR-297): modules, sub-functions, REQ_F sequences, interfaces,
    /// interface items, REQ_DS43 and REQ_NF. After deleting or moving a requirement run tools/scripts/renumber-requirements.mjs.
    /// </summary>
    private static void CheckNumbering(List<SourceIssue> issues, RequirementSet set)
    {
        void Gaps(string what, IEnumerable<int> numbers, SourceLocation? location)
        {
            var present = numbers.Distinct().Order().ToList();
            if (present.Count == 0)
            {
                return;
            }

            var missing = Enumerable.Range(1, present[^1]).Except(present).ToList();
            if (missing.Count > 0)
            {
                issues.Add(new SourceIssue(IssueSeverity.Error, "NUMBERING_GAP",
                    $"{what} skips {string.Join(", ", missing.Take(10))}{(missing.Count > 10 ? ", …" : "")} (numbers must be contiguous; run tools/scripts/renumber-requirements.mjs).", location));
            }
        }

        Gaps("SRS module numbering", set.Functional.Select(f => f.Module).Concat(set.Interfaces.Select(i => i.Module)), set.Functional.FirstOrDefault()?.Location);
        foreach (var module in set.Functional.GroupBy(f => f.Module))
        {
            var subs = module.Select(f => f.SubFunction).Concat(set.SubFunctions.Where(s => s.Module == module.Key).Select(s => s.Number));
            Gaps($"Module {module.Key} sub-function numbering", subs, module.First().Location);
            foreach (var sub in module.GroupBy(f => f.SubFunction))
            {
                Gaps($"REQ_F411{module.Key}.{sub.Key}.x numbering", sub.Select(f => f.Sequence), sub.First().Location);
            }
        }

        foreach (var module in set.Interfaces.GroupBy(i => i.Module))
        {
            Gaps($"Module {module.Key} interface numbering", module.Select(i => i.Number), module.First().Location);
        }

        foreach (var definition in set.InterfaceItems.GroupBy(i => i.InterfaceKey))
        {
            Gaps($"REQ_IO_A{definition.Key}.x numbering", definition.Select(i => i.Sequence), definition.First().Location);
        }

        Gaps("REQ_DS43 numbering", set.DataStructures.Select(d => d.Sequence), set.DataStructures.FirstOrDefault()?.Location);
        foreach (var section in set.NonFunctional.GroupBy(n => n.Section))
        {
            Gaps($"REQ_NF42{section.Key}.x numbering", section.Select(n => n.Sequence), section.First().Location);
        }
    }

    private static void CheckReferences(List<SourceIssue> issues, RequirementSet set)
    {
        var functional = set.Functional.Select(f => f.Id).ToHashSet(StringComparer.Ordinal);
        var references = set.DataStructures.SelectMany(d => d.RelatedFunctions.Select(r => (Owner: d.Id, Ref: r, d.Location)))
            .Concat(set.Interfaces.SelectMany(i => i.RelatedFunctions.Select(r => (Owner: "interface " + i.Key, Ref: r, i.Location))))
            .Concat(set.InterfaceItems.SelectMany(i => i.RelatedFunctions.Select(r => (Owner: i.Id, Ref: r, i.Location))))
            .Concat(set.TestCases.SelectMany(t => t.RelatedFunctions.Select(r => (Owner: t.Id, Ref: r, t.Location))));
        foreach (var (owner, reference, location) in references.Where(r => !functional.Contains(r.Ref)))
        {
            issues.Add(new SourceIssue(IssueSeverity.Error, "UNKNOWN_REQ_F", $"{owner} references undefined functional requirement '{reference}'.", location));
        }

        var interfaces = set.Interfaces.Select(i => i.Key).ToHashSet(StringComparer.Ordinal);
        foreach (var item in set.InterfaceItems.Where(i => !interfaces.Contains(i.InterfaceKey)))
        {
            issues.Add(new SourceIssue(IssueSeverity.Error, "ITEM_WITHOUT_INTERFACE", $"'{item.Id}' belongs to interface {item.InterfaceKey}, which is not defined.", item.Location));
        }

        foreach (var definition in set.Interfaces.Where(d => !set.InterfaceItems.Any(i => i.InterfaceKey == d.Key)))
        {
            issues.Add(new SourceIssue(IssueSeverity.Warning, "INTERFACE_WITHOUT_ITEMS", $"Interface {definition.Key} '{definition.Name}' has no REQ_IO items.", definition.Location));
        }
    }

    private static void CheckCoverage(List<SourceIssue> issues, RequirementSet set)
    {
        foreach (var row in Traceability.Build(set).Where(r => r.Coverage != "Covered"))
        {
            var missing = new List<string>(3);
            if (!row.HasData)
            {
                missing.Add("data structure");
            }

            if (!row.HasInterface)
            {
                missing.Add("interface");
            }

            if (!row.HasTests)
            {
                missing.Add("test case");
            }

            issues.Add(new SourceIssue(IssueSeverity.Warning, "TRACE_GAP", $"'{row.Requirement.Id}' has no {string.Join(", ", missing)}.", row.Requirement.Location));
        }
    }

    /// <summary>SRS 4.4、4.5 與 SDS 4.2 的介面標題（去掉章節前綴後）必須完全相同且同次序。</summary>
    private static void CheckInterfaceOrder(List<SourceIssue> issues, IReadOnlyList<OutlineEntry> srs, IReadOnlyList<OutlineEntry> sds)
    {
        var requirements = InterfaceHeadings(srs, "4.4.1");
        var prototype = InterfaceHeadings(srs, "4.5.1");
        var design = InterfaceHeadings(sds, "4.2.1");
        if (!requirements.SequenceEqual(prototype, StringComparer.Ordinal))
        {
            issues.Add(new SourceIssue(IssueSeverity.Error, "INTERFACE_ORDER", $"SRS 4.4 and SRS 4.5 interface lists differ ({requirements.Count} vs {prototype.Count} entries, first difference: {FirstDifference(requirements, prototype)})."));
        }

        if (!requirements.SequenceEqual(design, StringComparer.Ordinal))
        {
            issues.Add(new SourceIssue(IssueSeverity.Error, "INTERFACE_ORDER", $"SRS 4.4 and SDS 4.2 interface lists differ ({requirements.Count} vs {design.Count} entries, first difference: {FirstDifference(requirements, design)})."));
        }
    }

    internal static List<string> InterfaceHeadings(IEnumerable<OutlineEntry> outline, string prefix) =>
        outline.Where(e => e.Level is 4 or 5 && e.Text.StartsWith(prefix + ".", StringComparison.Ordinal))
            .Select(e => $"H{e.Level} {e.Text[(prefix.Length + 1)..]}")
            .ToList();

    private static string FirstDifference(List<string> left, List<string> right)
    {
        for (var i = 0; i < Math.Max(left.Count, right.Count); i++)
        {
            var l = i < left.Count ? left[i] : "(none)";
            var r = i < right.Count ? right[i] : "(none)";
            if (l != r)
            {
                return $"#{i + 1} '{l}' vs '{r}'";
            }
        }

        return "none";
    }

    private static void CheckOutline(List<SourceIssue> issues, string code, IReadOnlyList<OutlineEntry> expected, IReadOnlyList<OutlineEntry> actual, IssueSeverity severity)
    {
        foreach (var difference in ReferenceOutline.Compare(expected, actual))
        {
            issues.Add(new SourceIssue(severity, code, "Heading structure differs from BlueWhale: " + difference));
        }
    }

    /// <summary>SRS 4.3 的表清單（REQ_DS43）必須與實際資料庫一致；SDS 4.1 直接由資料庫產生。</summary>
    private static void CheckSchema(List<SourceIssue> issues, RequirementSet set, DatabaseSchema schema)
    {
        if (!schema.IsAvailable)
        {
            issues.Add(new SourceIssue(IssueSeverity.Warning, "SCHEMA_NOT_CHECKED", $"Database schema not read ({schema.Source}); SRS 4.3 vs SDS 4.1 vs database was not checked."));
            return;
        }

        var database = schema.Tables.Select(t => t.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var documented = set.DataStructures.Select(d => d.TableName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var d in set.DataStructures.Where(d => !database.Contains(d.TableName)))
        {
            issues.Add(new SourceIssue(IssueSeverity.Error, "TABLE_NOT_IN_DATABASE", $"'{d.Id}' table '{d.TableName}' does not exist in the database.", d.Location));
        }

        foreach (var table in schema.Tables.Where(t => !documented.Contains(t.Name)).Select(t => t.Name).Order(StringComparer.Ordinal))
        {
            issues.Add(new SourceIssue(IssueSeverity.Error, "TABLE_NOT_DOCUMENTED", $"Database table '{table}' has no REQ_DS43 entry in any data-structure.md."));
        }
    }

    private static void CheckParity(List<SourceIssue> issues, RequirementSet set)
    {
        // A planned BlueWhale screen reserves its MyERP number even before that screen is implemented.
        foreach (var entry in set.Parity.Where(p => p.Kind == ParityKind.Interface &&
            !IsParityDone(p.Status) &&
            (p.MyErpRef == p.BlueWhaleRef || p.BlueWhaleRef is "4.4.1.5.9" or "4.4.1.5.10")))
        {
            var parts = entry.MyErpRef.Split('.');
            if (parts.Length != 5 || parts[0] != "4" || parts[1] != "4" || parts[2] != "1" ||
                !int.TryParse(parts[3], out var module) || !int.TryParse(parts[4], out var number))
            {
                continue;
            }

            foreach (var definition in set.Interfaces.Where(i => i.Module == module && i.Number == number && i.Name != entry.Name))
            {
                issues.Add(new SourceIssue(IssueSeverity.Error, "PARITY_INTERFACE_CONFLICT",
                    $"Interface {definition.Key} '{definition.Name}' conflicts with reserved BlueWhale screen '{entry.Name}'.", definition.Location));
            }
        }

        foreach (var kind in set.Parity.GroupBy(p => p.Kind))
        {
            var open = kind.Count(p => !IsParityDone(p.Status));
            if (open > 0)
            {
                issues.Add(new SourceIssue(IssueSeverity.Warning, "PARITY_OPEN", $"BlueWhale parity ({kind.Key}): {open} of {kind.Count()} entries are not done yet."));
            }
        }

        var functional = set.Functional.Select(f => f.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var entry in set.Parity.Where(p => p.Kind == ParityKind.Function && IsParityDone(p.Status) && p.Status != "WONT_DO" && FunctionalId().IsMatch(p.MyErpRef) && !functional.Contains(p.MyErpRef)))
        {
            issues.Add(new SourceIssue(IssueSeverity.Error, "PARITY_MISSING_REQ", $"Parity entry {entry.BlueWhaleRef} is marked done but '{entry.MyErpRef}' is not defined in any requirements.md.", entry.Location));
        }
    }

    private static void CheckMissingSources(List<SourceIssue> issues, DocumentResult document)
    {
        if (document.MissingSources.Count > 0)
        {
            issues.Add(new SourceIssue(
                IssueSeverity.Warning,
                "MISSING_SOURCE",
                $"{Path.GetFileName(document.Path)}: {document.MissingSources.Count} narrative source file(s) not written yet: {string.Join(", ", document.MissingSources)}."));
        }
    }

    [GeneratedRegex(@"^REQ_F411\d+\.\d+\.\d+$")]
    private static partial Regex FunctionalId();
}
