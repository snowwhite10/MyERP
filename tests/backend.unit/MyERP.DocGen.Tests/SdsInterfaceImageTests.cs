using DocumentFormat.OpenXml.Packaging;
using MyERP.DocGen.Consistency;
using MyERP.DocGen.Generation;
using MyERP.DocGen.Sources;
using MyERP.DocGen.Word;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace MyERP.DocGen.Tests;

/// <summary>WU-DOC-P1-SDS-ALL-SHOTS：SDS 4.2 每個介面都要有內嵌圖片；未實作介面嵌入線框圖並註明 planned。</summary>
public sealed class SdsInterfaceImageTests
{
    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+ip1sAAAAASUVORK5CYII=");

    private static readonly InterfaceDefinition ClientCreate = new(8, 2, "Client Create Interface", [], new SourceLocation("ui-spec.md", 1));

    private static MemoryStream Word(Action<WordDocumentWriter> build)
    {
        var stream = new MemoryStream();
        using (var writer = new WordDocumentWriter(stream, "MyERP Software Design Specification (SDS) Document"))
        {
            build(writer);
            writer.Save();
        }

        stream.Position = 0;
        return stream;
    }

    [Fact]
    public void DOCGEN_SDSIMG_001_InterfaceWithoutImageInScreenshotSection_IsError()
    {
        using var docx = Word(w =>
        {
            w.Heading(2, "4.2 User Interface Design");
            w.Heading(4, "4.2.1.8 Settings Module");
            w.Heading(5, "4.2.1.8.1 Client View Interface");
            w.Image(Png);
            w.Caption("Figure 4.2.1.8.1 Client View Interface");
            w.Heading(5, "4.2.1.8.2 Client Create Interface");
            w.Paragraph("Missing: the system screenshot of Client Create Interface has not been captured yet.", italic: true);
            w.Heading(5, "4.2.1.8.3 Client Edit Interface");
        });

        var issues = OutputTextChecker.CheckWord("MyERP_SDS.docx", docx, screenshotSection: "4.2");

        issues.Should().HaveCount(2).And.OnlyContain(i => i.Code == OutputTextChecker.ImageMissingCode && i.Severity == IssueSeverity.Error);
        issues.Select(i => i.Location!.File).Should().Contain(f => f.Contains("4.2.1.8.2 Client Create Interface", StringComparison.Ordinal))
            .And.Contain(f => f.Contains("4.2.1.8.3 Client Edit Interface", StringComparison.Ordinal));
    }

    [Fact]
    public void DOCGEN_SDSIMG_002_InterfaceHeadingsOutsideScreenshotSection_AreNotChecked()
    {
        using var docx = Word(w =>
        {
            w.Heading(5, "4.4.1.8.2 Client Create Interface");
            w.Paragraph("Item table.");
            w.Heading(5, "4.21.1.1.1 Other");
        });

        OutputTextChecker.CheckWord("MyERP_SDS.docx", docx, screenshotSection: "4.2").Should().BeEmpty();
        docx.Position = 0;
        OutputTextChecker.CheckWord("MyERP_SDS.docx", docx).Should().BeEmpty();
    }

    [Fact]
    public void DOCGEN_SDSIMG_003_PlannedInterfaceEmbedsWireframeWithPlannedCaption()
    {
        var directory = Directory.CreateTempSubdirectory("myerp-sds-img-").FullName;
        try
        {
            var wireframe = Path.Combine(directory, "4.5.1.8.2.png");
            File.WriteAllBytes(wireframe, Png);
            InterfaceImage kind = InterfaceImage.None;
            using var docx = Word(w =>
            {
                w.Heading(2, "4.2 User Interface Design");
                w.Heading(5, "4.2.1.8.2 Client Create Interface");
                kind = InterfaceSections.SystemScreenshots(w, ClientCreate, null, null, "4.2.1", wireframe);
            });

            kind.Should().Be(InterfaceImage.Wireframe);
            OutputTextChecker.CheckWord("MyERP_SDS.docx", docx, screenshotSection: "4.2").Should().BeEmpty();
            docx.Position = 0;
            using var document = WordprocessingDocument.Open(docx, false);
            var body = document.MainDocumentPart!.Document!.Body!;
            body.Descendants<W.Drawing>().Should().ContainSingle();
            body.InnerText.Should().Contain("Figure 4.2.1.8.2.1 Client Create Interface (Wireframe \u2013 planned interface)")
                .And.NotContain("See the prototype");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void DOCGEN_SDSIMG_004_ImplementedInterfaceWithoutScreenshot_HasNoImageAndIsReported()
    {
        InterfaceImage kind = InterfaceImage.Screenshot;
        using var docx = Word(w =>
        {
            w.Heading(2, "4.2 User Interface Design");
            w.Heading(5, "4.2.1.8.2 Client Create Interface");
            kind = InterfaceSections.SystemScreenshots(w, ClientCreate, null, null, "4.2.1");
        });

        kind.Should().Be(InterfaceImage.None);
        OutputTextChecker.CheckWord("MyERP_SDS.docx", docx, screenshotSection: "4.2")
            .Should().ContainSingle(i => i.Code == OutputTextChecker.ImageMissingCode);
    }

    [Fact]
    public void DOCGEN_SDSIMG_005_PlannedInterfaceWithoutWireframeFile_Throws()
    {
        using var stream = new MemoryStream();
        using var writer = new WordDocumentWriter(stream, "SDS");
        var act = () => InterfaceSections.SystemScreenshots(writer, ClientCreate, null, null, "4.2.1", Path.Combine(Path.GetTempPath(), "no-such-wireframe-8.2.png"));

        act.Should().Throw<FileNotFoundException>().WithMessage("*8.2*");
    }

    [Fact]
    public void DOCGEN_SDSIMG_006_PlannedInterfacesAreReadFromTheFirstTableColumn()
    {
        var root = Directory.CreateTempSubdirectory("myerp-planned-").FullName;
        try
        {
            var layout = new RepositoryLayout(root);
            layout.PlannedInterfaces().Should().BeEmpty();
            Directory.CreateDirectory(Path.GetDirectoryName(layout.PlannedInterfacesFile)!);
            File.WriteAllLines(layout.PlannedInterfacesFile,
            [
                "# Planned interfaces", "", "| Interface | Name | Reason |", "|---|---|---|",
                "| 8.71 | Confirmation / Prompt Box Interface | Template |", "| 8.86 | Tax Calculation Interface | Phase 2 |",
                "Text 8.99 is not a row.",
            ]);

            layout.PlannedInterfaces().Should().BeEquivalentTo(["8.71", "8.86"]);
            layout.WireframeScreenshot("8.71").Should().EndWith(Path.Combine("docs", "99-output", "prototypes", "4.5.1.8.71.png"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
