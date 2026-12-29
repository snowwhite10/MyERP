using MyERP.DocGen.Schema;

namespace MyERP.DocGen.Sources;

/// <summary>
/// 文件輸出範圍（MASTER_PROMPT 15.1，v1.17）：未開發的內容不輸出到 SRS、SDS 與需求總表，但保留在 docs/02-modules 作設計草稿。
/// <list type="bullet">
/// <item>全部介面都仍登記在 planned-interfaces.md 的模組（第二期）整個不輸出；</item>
/// <item>已開發模組裡登記在 planned-interfaces.md 的介面及其 REQ_IO 項目不輸出；</item>
/// <item>登記在 undeveloped-functions.md 的子功能或需求不輸出；子功能的需求全部不輸出時，子功能本身也不輸出。</item>
/// </list>
/// 未開發的子功能與介面要排在所屬模組最後，輸出才不跳號（NUMBERING_GAP 檢查）。
/// 只追溯到未開發需求的資料表也不輸出（ADR-308），編號同樣排在最後；其他資料表照實際資料庫輸出，只移除指向未開發需求的追溯。
/// </summary>
public static class DocumentScope
{
    /// <summary>Modules whose interfaces are all planned (not developed yet).</summary>
    public static IReadOnlySet<int> UndevelopedModules(RequirementSet set, IReadOnlySet<string> planned)
    {
        ArgumentNullException.ThrowIfNull(set);
        ArgumentNullException.ThrowIfNull(planned);
        return set.Interfaces.GroupBy(i => i.Module).Where(g => g.All(i => planned.Contains(i.Key))).Select(g => g.Key).ToHashSet();
    }

    /// <summary>
    /// A copy of the set without undeveloped modules, planned interfaces and the requirements named in
    /// <paramref name="undeveloped"/> (a whole sub-function <c>REQ_F4115.14</c> or one requirement <c>REQ_F4117.3.8</c>).
    /// </summary>
    public static RequirementSet Documented(RequirementSet set, IReadOnlySet<string> planned, IReadOnlySet<string>? undeveloped = null)
    {
        var skip = UndevelopedModules(set, planned);
        undeveloped ??= new HashSet<string>(StringComparer.Ordinal);
        bool Undeveloped(FunctionalRequirement f) =>
            skip.Contains(f.Module) || undeveloped.Contains(f.Id) || undeveloped.Contains($"REQ_F411{f.Module}.{f.SubFunction}");

        var functional = set.Functional.Where(f => !Undeveloped(f)).ToList();
        var kept = functional.Select(f => f.Id).ToHashSet(StringComparer.Ordinal);
        var dropped = set.Functional.Where(Undeveloped).Select(f => f.Id).ToHashSet(StringComparer.Ordinal);
        IReadOnlyList<string> Trace(IReadOnlyList<string> related) => [.. related.Where(r => !dropped.Contains(r))];

        var result = new RequirementSet();
        // A sub-function stays when one of its requirements stays (or when it never had any).
        result.SubFunctions.AddRange(set.SubFunctions.Where(s => !skip.Contains(s.Module) &&
            (functional.Any(f => f.Module == s.Module && f.SubFunction == s.Number) ||
             !set.Functional.Any(f => f.Module == s.Module && f.SubFunction == s.Number))));
        result.Functional.AddRange(functional);
        result.NonFunctional.AddRange(set.NonFunctional);
        result.DataStructures.AddRange(set.DataStructures.Where(d => !OnlyFor(d, dropped)).Select(d => d with { RelatedFunctions = Trace(d.RelatedFunctions) }));
        result.Interfaces.AddRange(set.Interfaces.Where(i => !skip.Contains(i.Module) && !planned.Contains(i.Key))
            .Select(i => i with { RelatedFunctions = Trace(i.RelatedFunctions) }));
        result.InterfaceItems.AddRange(set.InterfaceItems.Where(i => !skip.Contains(i.Module) && !planned.Contains(i.InterfaceKey))
            .Select(i => i with { RelatedFunctions = Trace(i.RelatedFunctions) }));
        // A test case that only verifies undeveloped requirements is not traced.
        result.TestCases.AddRange(set.TestCases.Where(t => t.RelatedFunctions.Count == 0 || t.RelatedFunctions.Any(r => !dropped.Contains(r)))
            .Select(t => t with { RelatedFunctions = Trace(t.RelatedFunctions) }));
        result.Parity.AddRange(set.Parity);
        result.Issues.AddRange(set.Issues);
        return result;
    }

    /// <summary>
    /// The database schema without the tables that <see cref="Documented"/> left out, so that SDS 4.1, the wireframes and
    /// the schema check use the same tables as SRS 4.3. A table without any REQ_DS43 entry stays and is still reported.
    /// </summary>
    public static DatabaseSchema DocumentedSchema(DatabaseSchema schema, RequirementSet all, RequirementSet documented)
    {
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(all);
        ArgumentNullException.ThrowIfNull(documented);
        var omitted = all.DataStructures.Select(d => d.TableName)
            .Except(documented.DataStructures.Select(d => d.TableName), StringComparer.OrdinalIgnoreCase)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return schema with { Tables = [.. schema.Tables.Where(t => !omitted.Contains(t.Name))] };
    }

    /// <summary>A table that is traced to requirements, all of which are undeveloped.</summary>
    private static bool OnlyFor(DataStructureRequirement table, IReadOnlySet<string> dropped) =>
        table.RelatedFunctions.Count > 0 && table.RelatedFunctions.All(dropped.Contains);
}
