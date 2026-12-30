using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace MyERP.DocGen.Word;

/// <summary>One line of the table of contents as laid out by Word.</summary>
public sealed record TocLine(string Text, int Page);

/// <summary>
/// Writes the finished table of contents into a generated document. Updating the field on open makes Word number every
/// entry 1, because it runs before a long document is paginated; so the entries are stored and the update flag is removed.
/// </summary>
public static class TableOfContentsPages
{
    public static void Apply(Stream stream, IReadOnlyList<TocLine> lines)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(lines);
        using var document = WordprocessingDocument.Open(stream, isEditable: true);
        var main = document.MainDocumentPart!;
        var body = main.Document!.Body!;
        var headings = body.Elements<Paragraph>().Where(p => Level(p) > 0).ToList();
        if (headings.Count != lines.Count)
        {
            throw new InvalidOperationException($"Word listed {lines.Count} table of contents entries for {headings.Count} headings.");
        }

        var field = body.Descendants<SimpleField>().Single(f => f.Instruction?.Value?.TrimStart().StartsWith("TOC ", StringComparison.Ordinal) == true);
        var placeholder = field.Ancestors<Paragraph>().First();
        for (var i = 0; i < headings.Count; i++)
        {
            if (Normalize(headings[i].InnerText) != Normalize(lines[i].Text))
            {
                throw new InvalidOperationException($"Table of contents entry '{lines[i].Text}' does not match heading '{headings[i].InnerText}'.");
            }

            var bookmark = headings[i].GetFirstChild<BookmarkStart>()!.Name!.Value!;
            var entry = new Paragraph(new ParagraphProperties
            {
                ParagraphStyleId = new ParagraphStyleId { Val = ReferenceStyles.TocStyleId(Level(headings[i])) },
            });
            if (i == 0)
            {
                entry.Append(FieldChar(FieldCharValues.Begin), Code(field.Instruction!.Value!), FieldChar(FieldCharValues.Separate));
            }

            entry.Append(new Hyperlink(
                new Run(new Text(headings[i].InnerText) { Space = SpaceProcessingModeValues.Preserve }),
                new Run(new TabChar()),
                FieldChar(FieldCharValues.Begin),
                Code($" PAGEREF {bookmark} \\h "),
                FieldChar(FieldCharValues.Separate),
                new Run(new Text(lines[i].Page.ToString(CultureInfo.InvariantCulture))),
                FieldChar(FieldCharValues.End))
            { Anchor = bookmark, History = true });
            body.InsertBefore(entry, placeholder);
        }

        body.InsertBefore(new Paragraph(FieldChar(FieldCharValues.End)), placeholder);
        placeholder.Remove();
        main.DocumentSettingsPart!.Settings!.RemoveAllChildren<UpdateFieldsOnOpen>();
    }

    private static int Level(Paragraph paragraph)
    {
        var style = paragraph.ParagraphProperties?.ParagraphStyleId?.Val?.Value;
        return style is { Length: 8 } && style.StartsWith("Heading", StringComparison.Ordinal) ? style[7] - '0' : 0;
    }

    private static string Normalize(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static Run FieldChar(FieldCharValues type) => new(new FieldChar { FieldCharType = type });

    private static Run Code(string instruction) => new(new FieldCode(instruction) { Space = SpaceProcessingModeValues.Preserve });
}
