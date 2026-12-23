using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using MyERP.DocGen.Markdown;
using MyERP.DocGen.Word;

namespace MyERP.DocGen.Tests;

/// <summary>DOCGEN-LIST-001～005：編號清單以空行分隔時不得每項都由 1 起算（SRS 3.1 Interview）。</summary>
public sealed class MarkdownListTests
{
    [Fact]
    public void DOCGEN_LIST_001_BlankLineSeparatedOrderedItemsFormOneList()
    {
        var document = MarkdownDocument.Parse("Intro.\n\n1. First\n\n2. Second\n\n\n3. Third\n\nAfter.\n");

        var lists = document.Blocks.OfType<MarkdownList>().ToList();
        lists.Should().ContainSingle();
        lists[0].Ordered.Should().BeTrue();
        lists[0].Items.Should().Equal("First", "Second", "Third");
        lists[0].Start.Should().Be(1);
        document.Blocks.OfType<MarkdownParagraph>().Select(p => p.Text).Should().Equal("Intro.", "After.");
    }

    [Fact]
    public void DOCGEN_LIST_002_OrderedListKeepsSourceStartNumber()
    {
        var document = MarkdownDocument.Parse("Text.\n\n4. Fourth\n5. Fifth\n");

        var list = document.Blocks.OfType<MarkdownList>().Single();
        list.Start.Should().Be(4);
        list.Items.Should().Equal("Fourth", "Fifth");
    }

    [Fact]
    public void DOCGEN_LIST_003_ParagraphOrDifferentListKindEndsTheList()
    {
        var document = MarkdownDocument.Parse("1. One\n\nMiddle paragraph.\n\n1. Again\n\n- Bullet\n\n- Bullet two\n");

        var lists = document.Blocks.OfType<MarkdownList>().ToList();
        lists.Should().HaveCount(3);
        lists[0].Items.Should().Equal("One");
        lists[1].Items.Should().Equal("Again");
        lists[1].Ordered.Should().BeTrue();
        lists[2].Ordered.Should().BeFalse();
        lists[2].Items.Should().Equal("Bullet", "Bullet two");
    }

    [Fact]
    public void DOCGEN_LIST_004_TrailingBlankLinesDoNotSwallowFollowingBlocks()
    {
        var document = MarkdownDocument.Parse("1. Only\n\n\n## Heading\n");

        document.Blocks.Should().HaveCount(2);
        document.Blocks[0].Should().BeOfType<MarkdownList>();
        document.Blocks[1].Should().BeOfType<MarkdownHeading>();
    }

    [Fact]
    public void DOCGEN_LIST_005_WordNumbersLooseListConsecutively()
    {
        var blocks = MarkdownDocument.Parse("1. Alpha\n\n2. Beta\n\n3. Gamma\n").Blocks;
        using var stream = new MemoryStream();
        using (var writer = new WordDocumentWriter(stream, "List test"))
        {
            NarrativeRenderer.RenderBlocks(writer, blocks);
            writer.Save();
        }

        using var word = WordprocessingDocument.Open(stream, false);
        var texts = word.MainDocumentPart!.Document!.Body!.Elements<Paragraph>()
            .Select(p => p.InnerText)
            .Where(t => t.Length > 0)
            .ToList();
        texts.Should().Equal("1. Alpha", "2. Beta", "3. Gamma");
    }
}
