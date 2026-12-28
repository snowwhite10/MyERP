namespace MyERP.DocGen.Sources;

/// <summary>
/// 文件輸出範圍（MASTER_PROMPT 15.1，v1.17）：全部介面都仍登記在 planned-interfaces.md 的模組尚未開發，
/// 不輸出到 SRS、SDS 與需求總表；其需求保留在 docs/02-modules 作設計草稿。模組有一個介面實作並移出 planned 清單後自動輸出。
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

    /// <summary>A copy of the set without the sub-functions, requirements, interfaces and items of undeveloped modules.</summary>
    public static RequirementSet Documented(RequirementSet set, IReadOnlySet<string> planned)
    {
        var skip = UndevelopedModules(set, planned);
        var result = new RequirementSet();
        result.SubFunctions.AddRange(set.SubFunctions.Where(s => !skip.Contains(s.Module)));
        result.Functional.AddRange(set.Functional.Where(f => !skip.Contains(f.Module)));
        result.NonFunctional.AddRange(set.NonFunctional);
        result.DataStructures.AddRange(set.DataStructures);
        result.Interfaces.AddRange(set.Interfaces.Where(i => !skip.Contains(i.Module)));
        result.InterfaceItems.AddRange(set.InterfaceItems.Where(i => !skip.Contains(i.Module)));
        result.TestCases.AddRange(set.TestCases);
        result.Parity.AddRange(set.Parity);
        result.Issues.AddRange(set.Issues);
        return result;
    }
}
