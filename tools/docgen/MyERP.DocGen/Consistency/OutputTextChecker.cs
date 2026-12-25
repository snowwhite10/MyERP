using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using MyERP.DocGen.Sources;
using MyERP.DocGen.Word;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace MyERP.DocGen.Consistency;

/// <summary>
/// 掃描已產生的 SRS／SDS（DOCX）與需求總表（XLSX）全部文字，落實 MASTER_PROMPT 第 15 節：
/// 正式文件只可用英文（CR-H10），不得提及內部參考系統（CR-H14）；並禁止截圖章節留 [Pending]。
/// 同一章節（或同一工作表欄）的命中合併為一個 Error，列出筆數與前五個位置。
/// </summary>
public static partial class OutputTextChecker
{
    public const string CjkCode = "OUTPUT_CJK";
    public const string ForbiddenNameCode = "OUTPUT_FORBIDDEN_NAME";
    public const string PendingScreenshotCode = "OUTPUT_PENDING_SCREENSHOT";
    public const string ImageMissingCode = "OUTPUT_UI_IMAGE_MISSING";
    public const string InternalReferenceCode = "OUTPUT_INTERNAL_REFERENCE";
    public const string SpellingVariantCode = "OUTPUT_SPELLING_VARIANT";
    public const string ExternalAccessCode = "OUTPUT_EXTERNAL_ACCESS";
    public const string FigureNumberCode = "OUTPUT_FIGURE_NUMBER";

    /// <summary>Heading level of one interface inside the screenshot chapter (for example 4.2.1.8.2 Client Create Interface).</summary>
    private const int InterfaceHeadingLevel = 5;
    private const int MaxPositions = 5;
    private const int SnippetLength = 40;

    [GeneratedRegex(@"blue[\s\-_]*whale|lanwei|藍微|蓝微", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ForbiddenNamePattern();

    /// <summary>
    /// Project-internal files and process words that a customer document must not cite (ADR-297): the AI instructions,
    /// repository paths and Markdown files, decision-record numbers, work units, progress records and the document generator.
    /// </summary>
    [GeneratedRegex(@"\bMASTER_PROMPT\b|\bCLAUDE\.md\b|\bAGENTS\.md\b|\bstate\.json\b|\bdocs/|\b[\w-]+\.md\b|\bADR-\d+|\bwork[- ]units?\b|\bWU-[A-Z]|(?-i:\bDocGen\b)|\bdocument generator\b|\bprogress (?:report|record|register|log)\b|\bai[- ]runner\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex InternalReferencePattern();

    /// <summary>British spellings; the documents use American English throughout (third-party review checklist item 12).</summary>
    [GeneratedRegex(@"\b(?:un)?(?:authori|organi|reali|recogni|synchroni|capitali|emphasi|optimi|priori|minimi|maximi|summari|categori|normali|finali|initiali|customi|seriali|utili|standardi|visuali|itemi|locali|characteri|harmoni|apologi)s(?:e|es|ed|ing|ation|ations)\b|\b(?:behaviour|colour|centre|honour|labour|favour|neighbour|catalogue|licence)s?\b|\b(?:behavioural|coloured|honoured|favoured|analysed|analysing)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SpellingVariantPattern();

    /// <summary>
    /// MyERP is an internal system reached over the company intranet; documents must not describe access from or links to
    /// outside networks (third-party review checklist item 5).
    /// </summary>
    [GeneratedRegex(@"\binternet\b|\bpublic(?:ly)?[- ](?:repository|network|internet|access(?:ible)?|url|endpoint|website)\b|\bcloud\b|\bSaaS\b|\bCDN\b|\bthird[- ]party (?:service|api|website|cloud)\b|\bremote access\b|\baccessible from anywhere\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ExternalAccessPattern();

    [GeneratedRegex(@"^Figure\s+(\d+(?:\.\d+)*)\s", RegexOptions.CultureInvariant)]
    private static partial Regex FigureNumberPattern();

    [GeneratedRegex(@"^(\d+(?:\.\d+)*)(?:\s|$)", RegexOptions.CultureInvariant)]
    private static partial Regex HeadingNumberPattern();

    /// <summary>CJK 統一表意文字（含擴充與相容區）、部首、符號與標點、假名、注音、諺文及全形／半形字元。</summary>
    public static bool ContainsCjk(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return FirstCjkIndex(text) >= 0;
    }

    public static bool ContainsForbiddenName(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return ForbiddenNamePattern().IsMatch(text);
    }

    /// <param name="fileName">報告中顯示的檔名。</param>
    /// <param name="docx">DOCX 內容。</param>
    /// <param name="screenshotSection">截圖章節編號（SRS 為 4.5、SDS 為 4.2）；該章及其子章的 [Pending] 段落即 Error；
    /// 該章內每個介面標題（第 5 級）之後到下一個標題之前沒有內嵌圖片也是 Error（OUTPUT_UI_IMAGE_MISSING，WU-DOC-P1-SDS-ALL-SHOTS）。</param>
    public static IReadOnlyList<SourceIssue> CheckWord(string fileName, Stream docx, string? screenshotSection = null)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(docx);
        var hits = new HitCollector(fileName, "paragraph");
        using var document = WordprocessingDocument.Open(docx, false);
        var title = document.PackageProperties.Title;
        if (!string.IsNullOrEmpty(title))
        {
            hits.Inspect("(document properties)", "title", title);
        }

        var main = document.MainDocumentPart;
        var body = main?.Document?.Body;
        if (body is not null)
        {
            var headingStyles = Enumerable.Range(1, 6).Select(ReferenceStyles.HeadingStyleId).ToHashSet(StringComparer.Ordinal);
            var section = "(cover)";
            var sectionNumber = "";
            var index = 0;
            var figures = 0;
            // Interface heading inside the screenshot chapter that has not yet been followed by an embedded image.
            (string Section, string Position)? imageless = null;
            void CloseInterface()
            {
                if (imageless is { } open)
                {
                    hits.Add(ImageMissingCode, open.Section, open.Position, Snippet(open.Section, 0), "interface heading(s) without an embedded image");
                }

                imageless = null;
            }

            foreach (var paragraph in body.Descendants<W.Paragraph>())
            {
                index++;
                var text = paragraph.InnerText;
                var style = paragraph.ParagraphProperties?.ParagraphStyleId?.Val?.Value;
                var position = index.ToString(CultureInfo.InvariantCulture);
                if (style is not null && headingStyles.Contains(style) && text.Length > 0)
                {
                    CloseInterface();
                    section = text;
                    var number = HeadingNumberPattern().Match(text);
                    sectionNumber = number.Success ? number.Groups[1].Value : "";
                    figures = 0;
                    if (screenshotSection is not null
                        && style == ReferenceStyles.HeadingStyleId(InterfaceHeadingLevel)
                        && sectionNumber.StartsWith(screenshotSection + ".", StringComparison.Ordinal))
                    {
                        imageless = (section, position);
                    }
                }
                else if (imageless is not null && paragraph.Descendants<W.Drawing>().Any())
                {
                    imageless = null;
                }

                hits.Inspect(section, position, text);

                // The n-th figure under heading 4.1.1.1 must be "Figure 4.1.1.1.n" (third-party review checklist item 8).
                if (style == ReferenceStyles.CaptionStyleId && text.StartsWith("Figure", StringComparison.Ordinal) && sectionNumber.Length > 0)
                {
                    var expected = string.Create(CultureInfo.InvariantCulture, $"{sectionNumber}.{++figures}");
                    var actual = FigureNumberPattern().Match(text);
                    if (!actual.Success || actual.Groups[1].Value != expected)
                    {
                        hits.Add(FigureNumberCode, section, position, Snippet(text, 0), $"figure caption(s) not numbered after their section (expected Figure {expected} …)");
                    }
                }

                if (screenshotSection is not null
                    && text.StartsWith("[Pending]", StringComparison.Ordinal)
                    && (sectionNumber == screenshotSection || sectionNumber.StartsWith(screenshotSection + ".", StringComparison.Ordinal)))
                {
                    hits.Add(PendingScreenshotCode, section, position, Snippet(text, 0), "placeholder(s) instead of an embedded screenshot");
                    imageless = null; // already reported for this interface
                }
            }

            CloseInterface();
        }

        if (main is not null)
        {
            foreach (var header in main.HeaderParts)
            {
                hits.Inspect("(header)", "header", header.Header?.InnerText ?? "");
            }

            foreach (var footer in main.FooterParts)
            {
                hits.Inspect("(footer)", "footer", footer.Footer?.InnerText ?? "");
            }
        }

        return hits.ToIssues();
    }

    public static IReadOnlyList<SourceIssue> CheckWorkbook(string fileName, Stream xlsx)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(xlsx);
        var hits = new HitCollector(fileName, "cell");
        using var document = SpreadsheetDocument.Open(xlsx, false);
        var workbookPart = document.WorkbookPart;
        if (workbookPart?.Workbook?.Sheets is null)
        {
            return [];
        }

        var shared = workbookPart.SharedStringTablePart?.SharedStringTable?.Elements<SharedStringItem>().Select(s => s.InnerText).ToList() ?? [];
        foreach (var sheet in workbookPart.Workbook.Sheets.Elements<Sheet>())
        {
            var name = sheet.Name?.Value ?? "";
            hits.Inspect($"sheet name '{name}'", "name", name);
            if (sheet.Id?.Value is not { } id || workbookPart.GetPartById(id) is not WorksheetPart part || part.Worksheet is null)
            {
                continue;
            }

            foreach (var cell in part.Worksheet.Descendants<Cell>())
            {
                var reference = cell.CellReference?.Value ?? "?";
                var text = CellText(cell, shared);
                var column = new string(reference.TakeWhile(char.IsLetter).ToArray());
                hits.Inspect($"sheet '{name}' column {column}", reference, text);
            }
        }

        return hits.ToIssues();
    }

    private static string CellText(Cell cell, List<string> shared)
    {
        if (cell.DataType?.Value == CellValues.SharedString
            && int.TryParse(cell.CellValue?.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i)
            && i >= 0 && i < shared.Count)
        {
            return shared[i];
        }

        return cell.InlineString?.InnerText ?? cell.CellValue?.Text ?? "";
    }

    private static int FirstCjkIndex(string text)
    {
        var index = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            if (IsCjk(rune.Value))
            {
                return index;
            }

            index += rune.Utf16SequenceLength;
        }

        return -1;
    }

    private static bool IsCjk(int c) =>
        c is (>= 0x1100 and <= 0x11FF)      // Hangul Jamo
          or (>= 0x2E80 and <= 0x9FFF)      // 部首、CJK 符號與標點、假名、注音、相容、擴充 A、統一表意文字
          or (>= 0xA960 and <= 0xA97F)      // Hangul Jamo Extended-A
          or (>= 0xAC00 and <= 0xD7FF)      // Hangul Syllables / Jamo Extended-B
          or (>= 0xF900 and <= 0xFAFF)      // CJK Compatibility Ideographs
          or (>= 0xFE30 and <= 0xFE4F)      // CJK Compatibility Forms
          or (>= 0xFF00 and <= 0xFFEF)      // 全形／半形字元（含「（」「；」）
          or (>= 0x20000 and <= 0x3FFFF);   // 擴充 B 以後

    private static string Snippet(string text, int at)
    {
        var start = Math.Max(0, at - (SnippetLength / 4));
        if (start > 0 && char.IsLowSurrogate(text[start]))
        {
            start--;
        }

        var length = Math.Min(SnippetLength, text.Length - start);
        if (length > 0 && start + length < text.Length && char.IsHighSurrogate(text[start + length - 1]))
        {
            length--;
        }

        return (start > 0 ? "…" : "") + text.Substring(start, length).ReplaceLineEndings(" ") + (start + length < text.Length ? "…" : "");
    }

    private sealed class HitCollector(string fileName, string unit)
    {
        private readonly Dictionary<(string Code, string Section), Group> _groups = [];
        private readonly List<(string Code, string Section)> _order = [];

        public void Inspect(string section, string position, string text)
        {
            if (text.Length == 0)
            {
                return;
            }

            var cjk = FirstCjkIndex(text);
            if (cjk >= 0)
            {
                Add(CjkCode, section, position, Snippet(text, cjk), "contain CJK characters (English only, CR-H10)");
            }

            var name = ForbiddenNamePattern().Match(text);
            if (name.Success)
            {
                Add(ForbiddenNameCode, section, position, Snippet(text, name.Index), "mention the internal reference system (CR-H14)");
            }

            var internalReference = InternalReferencePattern().Match(text);
            if (internalReference.Success)
            {
                Add(InternalReferenceCode, section, position, Snippet(text, internalReference.Index), "cite project-internal files or process records (ADR-297)");
            }

            var spelling = SpellingVariantPattern().Match(text);
            if (spelling.Success)
            {
                Add(SpellingVariantCode, section, position, Snippet(text, spelling.Index), "use British spelling (use American English, ADR-297)");
            }

            var external = ExternalAccessPattern().Match(text);
            if (external.Success)
            {
                Add(ExternalAccessCode, section, position, Snippet(text, external.Index), "describe access from or links to outside networks (intranet-only system, ADR-297)");
            }
        }

        public void Add(string code, string section, string position, string sample, string problem)
        {
            var key = (code, section);
            if (!_groups.TryGetValue(key, out var group))
            {
                group = new Group(position, sample, problem);
                _groups[key] = group;
                _order.Add(key);
            }

            group.Positions.Add(position);
        }

        public List<SourceIssue> ToIssues() => _order.Select(key =>
        {
            var group = _groups[key];
            var shown = string.Join(", ", group.Positions.Take(MaxPositions)) + (group.Positions.Count > MaxPositions ? ", …" : "");
            var message = new StringBuilder()
                .Append(CultureInfo.InvariantCulture, $"{group.Positions.Count} {unit}(s) {group.Problem} at {unit} {shown}; first: '{group.Sample}'.")
                .ToString();
            var line = int.TryParse(group.FirstPosition, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : 0;
            var file = $"{fileName} § {key.Section}" + (line == 0 && unit == "cell" ? $" ({group.FirstPosition})" : "");
            return new SourceIssue(IssueSeverity.Error, key.Code, message, new SourceLocation(file, line));
        }).ToList();

        private sealed class Group(string firstPosition, string sample, string problem)
        {
            public string FirstPosition { get; } = firstPosition;

            public string Sample { get; } = sample;

            public string Problem { get; } = problem;

            public List<string> Positions { get; } = [];
        }
    }
}
