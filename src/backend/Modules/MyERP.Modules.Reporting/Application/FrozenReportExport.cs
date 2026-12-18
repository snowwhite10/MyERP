using MyERP.Shared.Errors;

namespace MyERP.Modules.Reporting.Application;

/// <summary>
/// One owner page as the export sees it. <see cref="Fingerprint"/> is a canonical text of everything that must stay
/// identical across pages of one saved set (dates, full-set totals); <see cref="TotalCount"/> is the view's row count.
/// </summary>
public sealed record FrozenExportPage<TRow>(int Page, long TotalCount, string Fingerprint, string? SourceSetToken,
    string? NextToken, IReadOnlyList<TRow> Items);

/// <summary>
/// Frozen operational report export (ADR-267, BR-BI-037). The owner's sourceSetToken is bound to the viewed filters
/// and page size, so the export reopens the viewed set with them and follows nextToken to the last page. Every
/// page must belong to the same set; otherwise, or above <see cref="MaxRows"/>, nothing is written.
/// </summary>
public static class FrozenReportExport
{
    /// <summary>Largest exportable view; larger sets are refused before any byte is written.</summary>
    public const int MaxRows = 10_000;

    /// <summary>Owner reads per export; the viewed page size is fixed by the token, so 10,000 rows need page size ≥ 20.</summary>
    public const int MaxPages = 500;

    /// <summary>Export reopens only the viewed set: sourceSetToken required, no continuation, page 1.</summary>
    public static void ValidateRequest(string? sourceSetToken, string? continuationToken, int page)
    {
        if (string.IsNullOrWhiteSpace(sourceSetToken))
            throw new RequestValidationException("sourceSetToken", "Export requires the viewed report's source set.");
        if (continuationToken is not null)
            throw new RequestValidationException("continuationToken", "Export reads from the first page; omit the continuation.");
        if (page != 1)
            throw new RequestValidationException("page", "Export starts at page 1.");
    }

    /// <summary>
    /// Reads page 1 with the source set, then each continuation, and returns every row once in owner order.
    /// <paramref name="read"/> gets null for the first page and the previous nextToken afterwards.
    /// </summary>
    public static async Task<(FrozenExportPage<TRow> Head, List<TRow> Rows)> CollectAsync<TRow>(int pageSize,
        Func<string?, Task<FrozenExportPage<TRow>>> read)
    {
        ArgumentNullException.ThrowIfNull(read);
        var head = await read(null);
        if (head.TotalCount > MaxRows)
            throw new BusinessRuleException("BI.REPORT.EXPORT_TOO_LARGE",
                $"The report has more than {MaxRows} rows; narrow the filters before exporting.");
        if (pageSize > 0 && (head.TotalCount + pageSize - 1) / pageSize > MaxPages)
            throw new BusinessRuleException("BI.REPORT.EXPORT_TOO_LARGE",
                $"Exporting would read more than {MaxPages} pages; view the report with a larger page size.");
        var rows = new List<TRow>((int)Math.Max(0, head.TotalCount));
        var current = head;
        for (var page = 1; ; page++)
        {
            var expected = (int)Math.Min(pageSize, Math.Max(0, head.TotalCount - rows.Count));
            var last = rows.Count + expected >= head.TotalCount;
            if (current.Page != page || current.TotalCount != head.TotalCount
                || !string.Equals(current.Fingerprint, head.Fingerprint, StringComparison.Ordinal)
                || !string.Equals(current.SourceSetToken, head.SourceSetToken, StringComparison.Ordinal)
                || current.Items.Count != expected || last != (current.NextToken is null))
                throw new BusinessRuleException("BI.REPORT.SOURCE_INCONSISTENT",
                    "Report pages do not belong to one unchanged saved source set; run the report again.");
            rows.AddRange(current.Items);
            if (last) break;
            current = await read(current.NextToken);
        }
        return (head, rows);
    }
}
