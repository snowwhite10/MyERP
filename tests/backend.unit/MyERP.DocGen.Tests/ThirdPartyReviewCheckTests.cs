using DocumentFormat.OpenXml.Packaging;
using MyERP.DocGen.Consistency;
using MyERP.DocGen.Generation;
using MyERP.DocGen.Schema;
using MyERP.DocGen.Sources;
using MyERP.DocGen.Word;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace MyERP.DocGen.Tests;

/// <summary>
/// ADR-297：第三方文件審查清單的自動檢查——圖號跟隨章節、標題與需求 ID 連續編號、四個章節模組一致、
/// 不引用內部檔案、美式拼寫、不描述外部網路存取。
/// </summary>
public sealed class ThirdPartyReviewCheckTests
{
    private static readonly SourceLocation Location = new("requirements.md", 1);

    private static MemoryStream Word(Action<WordDocumentWriter> build)
    {
        var stream = new MemoryStream();
        using (var writer = new WordDocumentWriter(stream, "MyERP Software Requirements Specification"))
        {
            build(writer);
            writer.Save();
        }

        stream.Position = 0;
        return stream;
    }

    private static FunctionalRequirement Functional(int module, int sub, int sequence) =>
        new($"REQ_F411{module}.{sub}.{sequence}", module, sub, sequence, "1.0", "System should enable user to work.", "Developer", "-", Location);

    private static IReadOnlyList<SourceIssue> Check(RequirementSet set, IReadOnlyList<OutlineEntry>? srs = null, IReadOnlyList<OutlineEntry>? sds = null) =>
        ConsistencyChecker.Check(new ConsistencyInput(set, DatabaseSchema.Unavailable("test"),
            new DocumentResult("SRS.docx", srs ?? ReferenceOutline.Srs, []),
            new DocumentResult("SDS.docx", sds ?? ReferenceOutline.Sds, [])));

    [Fact]
    public void DOCGEN_TPR_001_CaptionsAreNumberedAfterTheirSectionAndRestartPerHeading()
    {
        using var docx = Word(w =>
        {
            w.Heading(2, "4.1 Functional Requirements");
            w.Caption("Figure Overview");
            w.Caption("Figure 9.9 Stale Number");
            w.Heading(3, "4.1.1 General Functions");
            w.Caption("Figure Detail");
        });

        var captions = ReadCaptions(docx);
        captions.Should().Equal("Figure 4.1.1 Overview", "Figure 4.1.2 Stale Number", "Figure 4.1.1.1 Detail");
        docx.Position = 0;
        OutputTextChecker.CheckWord("MyERP_SRS.docx", docx).Should().BeEmpty();
    }

    [Fact]
    public void DOCGEN_TPR_002_InternalReferencesBritishSpellingAndExternalAccessAreErrors()
    {
        using var docx = Word(w =>
        {
            w.Heading(1, "1 Introduction");
            w.Paragraph("Details are in MASTER_PROMPT and ADR-12.");
            w.Paragraph("Only authorised users may change the colour.");
            w.Paragraph("Users reach the system over the internet.");
            w.Paragraph("Only authorized users on the company intranet may change the color.");
        });

        var codes = OutputTextChecker.CheckWord("MyERP_SRS.docx", docx).Select(i => i.Code).ToList();

        codes.Should().Contain([OutputTextChecker.InternalReferenceCode, OutputTextChecker.SpellingVariantCode, OutputTextChecker.ExternalAccessCode]);
    }

    [Fact]
    public void DOCGEN_TPR_003_GapsInModuleSubFunctionSequenceAndInterfaceNumbersAreErrors()
    {
        var set = new RequirementSet();
        set.Functional.Add(Functional(1, 1, 1));
        set.Functional.Add(Functional(1, 1, 3));
        set.Functional.Add(Functional(1, 3, 1));
        set.Functional.Add(Functional(3, 1, 1));
        set.Interfaces.Add(new InterfaceDefinition(1, 1, "Order View Interface", ["REQ_F4111.1.1"], Location));
        set.Interfaces.Add(new InterfaceDefinition(1, 3, "Order Edit Interface", ["REQ_F4111.1.3"], Location));
        set.Interfaces.Add(new InterfaceDefinition(3, 1, "Plan View Interface", ["REQ_F4113.1.1"], Location));

        var gaps = Check(set).Where(i => i.Code == "NUMBERING_GAP").Select(i => i.Message).ToList();

        gaps.Should().Contain(m => m.StartsWith("SRS module numbering skips 2", StringComparison.Ordinal))
            .And.Contain(m => m.StartsWith("Module 1 sub-function numbering skips 2", StringComparison.Ordinal))
            .And.Contain(m => m.StartsWith("REQ_F4111.1.x numbering skips 2", StringComparison.Ordinal))
            .And.Contain(m => m.StartsWith("Module 1 interface numbering skips 2", StringComparison.Ordinal));
    }

    [Fact]
    public void DOCGEN_TPR_004_ModuleWithRequirementsButNoInterfacesIsAnError()
    {
        var set = new RequirementSet();
        set.Functional.Add(Functional(1, 1, 1));

        Check(set).Should().Contain(i => i.Code == "MODULE_SECTION_MISMATCH" && i.Severity == IssueSeverity.Error);
    }

    [Fact]
    public void DOCGEN_TPR_005_SkippedHeadingNumbersPlaceholderTitlesAndDifferentModuleListsAreErrors()
    {
        IReadOnlyList<OutlineEntry> srs =
        [
            new(1, "4 Requirements"),
            new(2, "4.1 Functional Requirements"),
            new(3, "4.1.1 General Functions"),
            new(4, "4.1.1.1 Sales"),
            new(5, "4.1.1.1.1 Function 1"),
            new(5, "4.1.1.1.3 Orders"),
            new(4, "4.1.1.2 Purchase"),
            new(2, "4.4 Interface Requirements"),
            new(3, "4.4.1 Interfaces"),
            new(4, "4.4.1.1 Sales Module"),
        ];

        var issues = Check(new RequirementSet(), srs);

        issues.Should().Contain(i => i.Code == "HEADING_PLACEHOLDER" && i.Message.Contains("Function 1", StringComparison.Ordinal))
            .And.Contain(i => i.Code == "HEADING_SEQUENCE" && i.Message.Contains("should be numbered 4.1.1.1.2", StringComparison.Ordinal))
            .And.Contain(i => i.Code == "HEADING_SEQUENCE" && i.Message.Contains("should be numbered 4.2", StringComparison.Ordinal))
            .And.Contain(i => i.Code == "MODULE_SECTION_MISMATCH" && i.Message.Contains("SRS 4.4.1 lists [1 Sales]", StringComparison.Ordinal));
    }

    private static List<string> ReadCaptions(Stream docx)
    {
        using var document = WordprocessingDocument.Open(docx, false);
        return document.MainDocumentPart!.Document!.Body!.Descendants<W.Paragraph>()
            .Where(p => p.ParagraphProperties?.ParagraphStyleId?.Val?.Value == ReferenceStyles.CaptionStyleId)
            .Select(p => p.InnerText)
            .ToList();
    }
}
