using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using DocumentFormat.OpenXml.Wordprocessing;
using FluentAssertions;
using MyERP.DocGen.Word;
using Xunit;

namespace MyERP.DocGen.Tests;

public sealed class TableOfContentsPagesTests
{
    [Fact(DisplayName = "DOCGEN-TOC-001 The table of contents is stored with the page numbers from Word and is not updated on open")]
    public void StoresEntriesWithPageNumbers()
    {
        using var stream = Create();
        TableOfContentsPages.Apply(stream, WordPagination.Parse("1 Introduction\t20\r1.1 Purpose\t21\r"));

        using var document = WordprocessingDocument.Open(stream, false);
        var main = document.MainDocumentPart!;
        main.DocumentSettingsPart!.Settings!.Elements<UpdateFieldsOnOpen>().Should().BeEmpty();
        var entries = main.Document!.Body!.Elements<Paragraph>()
            .Where(p => p.ParagraphProperties?.ParagraphStyleId?.Val?.Value?.StartsWith("TOC", StringComparison.Ordinal) == true).ToList();
        entries.Select(p => p.ParagraphProperties!.ParagraphStyleId!.Val!.Value).Should().Equal("TOC1", "TOC2");
        entries.Select(p => string.Concat(p.Descendants<Text>().Select(t => t.Text))).Should().Equal("1 Introduction20", "1.1 Purpose21");
        entries.Select(p => p.GetFirstChild<Hyperlink>()!.Anchor!.Value)
            .Should().Equal(main.Document.Body.Descendants<BookmarkStart>().Select(b => b.Name!.Value));
        main.Document.Body.Descendants<FieldChar>().Count(c => c.FieldCharType! == FieldCharValues.Begin)
            .Should().Be(main.Document.Body.Descendants<FieldChar>().Count(c => c.FieldCharType! == FieldCharValues.End));
        new OpenXmlValidator().Validate(document, TestContext.Current.CancellationToken).Select(e => e.Description).Should().BeEmpty();
    }

    [Theory(DisplayName = "DOCGEN-TOC-002 A table of contents that does not match the headings is rejected")]
    [InlineData("1 Introduction\t20\r")]
    [InlineData("1 Introduction\t20\r1.1 Scope\t21\r")]
    public void RejectsMismatch(string text)
    {
        using var stream = Create();
        var apply = () => TableOfContentsPages.Apply(stream, WordPagination.Parse(text));
        apply.Should().Throw<InvalidOperationException>();
    }

    [Fact(DisplayName = "DOCGEN-TOC-003 A line without a page number is rejected")]
    public void RejectsLineWithoutPage()
    {
        var parse = () => WordPagination.Parse("1 Introduction\r");
        parse.Should().Throw<InvalidOperationException>();
    }

    private static MemoryStream Create()
    {
        var stream = new MemoryStream();
        using (var writer = new WordDocumentWriter(stream, "Test"))
        {
            writer.TableOfContents();
            writer.Heading(1, "1 Introduction");
            writer.Heading(2, "1.1 Purpose");
            writer.Save();
        }

        stream.Position = 0;
        return stream;
    }
}
