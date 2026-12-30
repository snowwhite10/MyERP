using System.Globalization;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using A = DocumentFormat.OpenXml.Drawing;
using DW = DocumentFormat.OpenXml.Drawing.Wordprocessing;
using PIC = DocumentFormat.OpenXml.Drawing.Pictures;

namespace MyERP.DocGen.Word;

/// <summary>產出文件中的一個標題，供一致性檢查比對章節結構與介面次序。</summary>
public sealed record OutlineEntry(int Level, string Text);

/// <summary>表格儲存格：<see cref="Span"/> 為合併欄數（gridSpan）。</summary>
public sealed record WordCell(string Text, bool Bold = false, int Span = 1, bool Center = false);

/// <summary>
/// 以 BlueWhale 版面寫 Word 文件的低階工具（OpenXML SDK）。
/// 只負責版面；章節內容由 SrsGenerator / SdsGenerator 決定。
/// </summary>
public sealed partial class WordDocumentWriter : IDisposable
{
    private readonly WordprocessingDocument _document;
    private readonly Body _body;
    private readonly string _footerId;
    private readonly List<OutlineEntry> _outline = [];

    // Figure numbers follow the section they appear in: the n-th figure under heading 4.1.1.1 is Figure 4.1.1.1.n.
    private string _figureSection = "";
    private int _figureCount;

    [GeneratedRegex(@"^(\d+(?:\.\d+)*)\s", RegexOptions.CultureInvariant)]
    private static partial Regex HeadingNumber();

    [GeneratedRegex(@"^Figure\s+(?:\d+(?:\.\d+)*\s+)?", RegexOptions.CultureInvariant)]
    private static partial Regex FigurePrefix();
    private bool _disposed;
    private uint _imageId;

    public WordDocumentWriter(Stream stream, string title)
    {
        ArgumentNullException.ThrowIfNull(stream);
        _document = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document);
        _document.PackageProperties.Title = title;
        _document.PackageProperties.Creator = "Developer";

        var main = _document.AddMainDocumentPart();
        _body = new Body();
        main.Document = new Document(_body);

        var styles = main.AddNewPart<StyleDefinitionsPart>();
        styles.Styles = ReferenceStyles.Create();

        // 沒有 Word 可排版時的後備；TableOfContentsPages 寫入目錄後移除。
        var settings = main.AddNewPart<DocumentSettingsPart>();
        settings.Settings = new Settings(new UpdateFieldsOnOpen { Val = true });

        var footer = main.AddNewPart<FooterPart>();
        footer.Footer = new Footer(PageNumberParagraph());
        _footerId = main.GetIdOfPart(footer);
    }

    public IReadOnlyList<OutlineEntry> Outline => _outline;

    public void Heading(int level, string text)
    {
        _outline.Add(new OutlineEntry(level, text));
        var number = HeadingNumber().Match(text);
        _figureSection = number.Success ? number.Groups[1].Value : "";
        _figureCount = 0;
        var id = _outline.Count.ToString(CultureInfo.InvariantCulture);
        _body.Append(new Paragraph(
            new ParagraphProperties { ParagraphStyleId = new ParagraphStyleId { Val = ReferenceStyles.HeadingStyleId(level) } },
            new BookmarkStart { Id = id, Name = $"_Toc{_outline.Count:D8}" },
            TextRun(text),
            new BookmarkEnd { Id = id }));
    }

    public void Paragraph(string text, bool bold = false, bool italic = false, bool center = false, string? styleId = null)
    {
        var properties = new ParagraphProperties();
        if (styleId is not null)
        {
            properties.ParagraphStyleId = new ParagraphStyleId { Val = styleId };
        }

        if (center)
        {
            properties.Justification = new Justification { Val = JustificationValues.Center };
        }

        _body.Append(new Paragraph(properties, TextRun(text, bold, italic)));
    }

    /// <summary>空段落（BlueWhale 在表與表之間留一個空段）。</summary>
    public void Blank() => _body.Append(new Paragraph());

    /// <param name="items">Item texts.</param>
    /// <param name="ordered">Numbered instead of bulleted.</param>
    /// <param name="start">Number of the first item (taken from the source list).</param>
    public void Bullets(IEnumerable<string> items, bool ordered = false, int start = 1)
    {
        var number = start - 1;
        foreach (var item in items)
        {
            number++;
            var prefix = ordered ? number.ToString(CultureInfo.InvariantCulture) + ". " : "• ";
            _body.Append(new Paragraph(
                new ParagraphProperties { Indentation = new Indentation { Left = "720", Hanging = "360" } },
                TextRun(prefix + item)));
        }
    }

    /// <summary>
    /// Figure caption. A caption starting with "Figure" is renumbered as Figure {section}.{n}: section is the number of the
    /// latest numbered heading and n counts the figures under it, so any number passed in is replaced.
    /// </summary>
    public void Caption(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var prefix = FigurePrefix().Match(text);
        if (prefix.Success && _figureSection.Length > 0)
        {
            text = string.Create(CultureInfo.InvariantCulture, $"Figure {_figureSection}.{++_figureCount} {text[prefix.Length..]}");
        }

        Paragraph(text, styleId: ReferenceStyles.CaptionStyleId);
    }

    /// <summary>在頁面可用寬度內等比例放置 PNG，圖說由來源的下一段提供。</summary>
    public void Image(byte[] png)
    {
        ArgumentNullException.ThrowIfNull(png);
        if (png.Length < 24 || !png.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
        {
            throw new InvalidDataException("Mermaid renderer did not return a PNG image.");
        }

        var pixelWidth = System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(16, 4));
        var pixelHeight = System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(20, 4));
        if (pixelWidth == 0 || pixelHeight == 0)
        {
            throw new InvalidDataException("Mermaid renderer returned an empty PNG image.");
        }

        var main = _document.MainDocumentPart!;
        var part = main.AddImagePart(ImagePartType.Png);
        using (var bytes = new MemoryStream(png, writable: false)) part.FeedData(bytes);
        var relationship = main.GetIdOfPart(part);
        const long maxWidth = 5_850_000L;
        const long maxHeight = 8_000_000L;
        var scale = Math.Min((double)maxWidth / pixelWidth, (double)maxHeight / pixelHeight);
        var width = (long)Math.Round(pixelWidth * scale);
        var height = (long)Math.Round(pixelHeight * scale);
        var id = ++_imageId;
        var drawing = new Drawing(new DW.Inline(
            new DW.Extent { Cx = width, Cy = height },
            new DW.EffectExtent { LeftEdge = 0, TopEdge = 0, RightEdge = 0, BottomEdge = 0 },
            new DW.DocProperties { Id = id, Name = $"Mermaid diagram {id}" },
            new DW.NonVisualGraphicFrameDrawingProperties(new A.GraphicFrameLocks { NoChangeAspect = true }),
            new A.Graphic(new A.GraphicData(
                new PIC.Picture(
                    new PIC.NonVisualPictureProperties(
                        new PIC.NonVisualDrawingProperties { Id = id, Name = $"diagram-{id}.png" },
                        new PIC.NonVisualPictureDrawingProperties()),
                    new PIC.BlipFill(new A.Blip { Embed = relationship }, new A.Stretch(new A.FillRectangle())),
                    new PIC.ShapeProperties(
                        new A.Transform2D(new A.Offset { X = 0, Y = 0 }, new A.Extents { Cx = width, Cy = height }),
                        new A.PresetGeometry(new A.AdjustValueList()) { Preset = A.ShapeTypeValues.Rectangle })))
            { Uri = "http://schemas.openxmlformats.org/drawingml/2006/picture" }))
        { DistanceFromTop = 0, DistanceFromBottom = 0, DistanceFromLeft = 0, DistanceFromRight = 0 });
        _body.Append(new Paragraph(
            new ParagraphProperties { Justification = new Justification { Val = JustificationValues.Center } },
            new Run(drawing)));
    }

    public void PageBreak() => _body.Append(new Paragraph(new Run(new Break { Type = BreakValues.Page })));

    /// <summary>目錄欄位（Heading 1–6，與 BlueWhale SRS 相同），內容與頁碼由 <see cref="TableOfContentsPages"/> 寫入。</summary>
    public void TableOfContents()
    {
        Paragraph("Table of Contents", bold: true);
        _body.Append(new Paragraph(new SimpleField(TextRun("Right-click and choose Update Field to refresh the table of contents."))
        {
            Instruction = " TOC \\o \"1-6\" \\h \\z \\u ",
        }));
    }

    /// <summary>
    /// BlueWhale 表格：固定版面、靠左、黑色單線框、無底色、儲存格內距 100。
    /// <paramref name="borderSize"/> 單位為 1/8 pt（8 = 1pt、6 = 0.75pt、4 = 0.5pt）。
    /// </summary>
    public void Table(IReadOnlyList<int> columnWidths, uint borderSize, IEnumerable<IReadOnlyList<WordCell>> rows, int minRowHeight = 0)
    {
        ArgumentNullException.ThrowIfNull(columnWidths);
        ArgumentNullException.ThrowIfNull(rows);
        var table = new Table(new TableProperties
        {
            TableStyle = new TableStyle { Val = "TableGrid" },
            TableWidth = new TableWidth { Width = columnWidths.Sum().ToString(CultureInfo.InvariantCulture), Type = TableWidthUnitValues.Dxa },
            TableJustification = new TableJustification { Val = TableRowAlignmentValues.Left },
            TableBorders = Borders(borderSize),
            TableLayout = new TableLayout { Type = TableLayoutValues.Fixed },
            TableCellMarginDefault = new TableCellMarginDefault(
                new TopMargin { Width = "100", Type = TableWidthUnitValues.Dxa },
                new TableCellLeftMargin { Width = 100, Type = TableWidthValues.Dxa },
                new BottomMargin { Width = "100", Type = TableWidthUnitValues.Dxa },
                new TableCellRightMargin { Width = 100, Type = TableWidthValues.Dxa }),
        });
        table.Append(new TableGrid(columnWidths.Select(w => new GridColumn { Width = w.ToString(CultureInfo.InvariantCulture) })));

        foreach (var cells in rows)
        {
            var row = new TableRow();
            if (minRowHeight > 0)
            {
                row.Append(new TableRowProperties(new TableRowHeight { Val = (uint)minRowHeight, HeightType = HeightRuleValues.AtLeast }));
            }

            var column = 0;
            foreach (var cell in cells)
            {
                var span = Math.Max(1, cell.Span);
                var width = columnWidths.Skip(column).Take(span).Sum();
                column += span;
                var properties = new TableCellProperties
                {
                    TableCellWidth = new TableCellWidth { Width = width.ToString(CultureInfo.InvariantCulture), Type = TableWidthUnitValues.Dxa },
                };
                if (span > 1)
                {
                    properties.GridSpan = new GridSpan { Val = span };
                }

                var paragraphProperties = new ParagraphProperties();
                if (cell.Center)
                {
                    paragraphProperties.Justification = new Justification { Val = JustificationValues.Center };
                }

                row.Append(new TableCell(properties, new Paragraph(paragraphProperties, TextRun(cell.Text, cell.Bold))));
            }

            table.Append(row);
        }

        _body.Append(table);
    }

    /// <summary>寫入最後的 section（A4、邊界、頁尾頁碼）並關閉文件。</summary>
    public void Save()
    {
        _body.Append(new SectionProperties(
            new FooterReference { Type = HeaderFooterValues.Default, Id = _footerId },
            new PageSize { Width = ReferenceStyles.A4Width, Height = ReferenceStyles.A4Height },
            new PageMargin
            {
                Top = ReferenceStyles.Margin,
                Right = (uint)ReferenceStyles.Margin,
                Bottom = ReferenceStyles.Margin,
                Left = (uint)ReferenceStyles.Margin,
                Header = ReferenceStyles.HeaderFooterDistance,
                Footer = ReferenceStyles.HeaderFooterDistance,
                Gutter = 0,
            }));
        _document.Save();
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _document.Dispose();
            _disposed = true;
        }
    }

    /// <summary>文字 run；換行轉為 &lt;w:br/&gt;。</summary>
    private static Run TextRun(string text, bool bold = false, bool italic = false)
    {
        var run = new Run();
        if (bold || italic)
        {
            var properties = new RunProperties();
            if (bold)
            {
                properties.Bold = new Bold();
            }

            if (italic)
            {
                properties.Italic = new Italic();
            }

            run.Append(properties);
        }

        var lines = (text ?? "").Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            if (i > 0)
            {
                run.Append(new Break());
            }

            run.Append(new Text(lines[i]) { Space = SpaceProcessingModeValues.Preserve });
        }

        return run;
    }

    private static TableBorders Borders(uint size)
    {
        T Border<T>()
            where T : BorderType, new() => new() { Val = BorderValues.Single, Size = size, Color = "000000", Space = 0 };

        return new TableBorders(
            Border<TopBorder>(),
            Border<LeftBorder>(),
            Border<BottomBorder>(),
            Border<RightBorder>(),
            Border<InsideHorizontalBorder>(),
            Border<InsideVerticalBorder>());
    }

    /// <summary>頁尾「Page X of Y」（BlueWhale 欠缺頁碼，MyERP 補上，reference-notes.md 2.3）。</summary>
    private static Paragraph PageNumberParagraph() =>
        new(
            new ParagraphProperties { Justification = new Justification { Val = JustificationValues.Center } },
            new Run(new Text("Page ") { Space = SpaceProcessingModeValues.Preserve }),
            new SimpleField(new Run(new Text("1"))) { Instruction = " PAGE " },
            new Run(new Text(" of ") { Space = SpaceProcessingModeValues.Preserve }),
            new SimpleField(new Run(new Text("1"))) { Instruction = " NUMPAGES " });
}
