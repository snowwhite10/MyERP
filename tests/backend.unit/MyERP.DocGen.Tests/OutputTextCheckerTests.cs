using MyERP.DocGen.Consistency;
using MyERP.DocGen.Excel;
using MyERP.DocGen.Sources;
using MyERP.DocGen.Word;

namespace MyERP.DocGen.Tests;

/// <summary>WU-DOC-P1-LANG-CHECK：正式輸出不得含 CJK、內部參考系統名稱，SDS 4.2／SRS 4.5 不得有截圖佔位（CR-H10／CR-H14）。</summary>
public sealed class OutputTextCheckerTests
{
    private static MemoryStream Word(Action<WordDocumentWriter> build, string title = "MyERP Software Requirements Specification")
    {
        var stream = new MemoryStream();
        using (var writer = new WordDocumentWriter(stream, title))
        {
            build(writer);
            writer.Save();
        }

        stream.Position = 0;
        return stream;
    }

    private static MemoryStream Workbook(params WorksheetContent[] sheets)
    {
        var stream = new MemoryStream();
        XlsxWriter.Write(stream, sheets);
        stream.Position = 0;
        return stream;
    }

    [Fact]
    public void Word_EnglishOnlyDocument_HasNoIssues()
    {
        using var docx = Word(w =>
        {
            w.Heading(1, "1 Introduction");
            w.Paragraph("Purpose — this document describes MyERP. Blue button; whale icon.");
            w.Table([2000, 2000], 4, [[new WordCell("Item"), new WordCell("Description")]]);
        });

        OutputTextChecker.CheckWord("MyERP_SRS.docx", docx).Should().BeEmpty();
    }

    [Fact]
    public void Word_CjkInHeadingParagraphAndTable_ReportsErrorPerSectionWithPosition()
    {
        using var docx = Word(w =>
        {
            w.Heading(3, "4.1.1 Functional Requirements（功能）");
            w.Heading(5, "4.4.1.8 Settings");
            w.Paragraph("Company name 公司名稱");
            w.Paragraph("English only");
            w.Table([2000, 2000], 4, [[new WordCell("Item"), new WordCell("Format：text")]]);
            w.Heading(5, "4.4.1.9 Users");
            w.Paragraph("User 使用者");
        });

        var issues = OutputTextChecker.CheckWord("MyERP_SRS.docx", docx);

        issues.Should().OnlyContain(i => i.Severity == IssueSeverity.Error && i.Code == OutputTextChecker.CjkCode);
        issues.Should().HaveCount(3);
        var settings = issues.Single(i => i.Location!.File.Contains("4.4.1.8 Settings", StringComparison.Ordinal));
        settings.Message.Should().Contain("2 paragraph(s)").And.Contain("公司名稱");
        settings.Location!.File.Should().StartWith("MyERP_SRS.docx");
        settings.Location.Line.Should().BePositive();
        issues.Should().ContainSingle(i => i.Location!.File.Contains("4.1.1 Functional Requirements", StringComparison.Ordinal));
        issues.Should().ContainSingle(i => i.Location!.File.Contains("4.4.1.9 Users", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("（")]
    [InlineData("；")]
    [InlineData("、")]
    [InlineData("「")]
    [InlineData("ｶ")]
    [InlineData("\U00020000")]
    public void ContainsCjk_FullWidthPunctuationKanaAndSupplementaryIdeographs_AreDetected(string text)
    {
        OutputTextChecker.ContainsCjk("Value " + text + " end").Should().BeTrue();
    }

    [Theory]
    [InlineData("Plain ASCII (half-width); punctuation, 100%.")]
    [InlineData("Em dash — ellipsis … bullet • arrow → café")]
    [InlineData("")]
    public void ContainsCjk_LatinAndCommonSymbols_AreNotDetected(string text)
    {
        OutputTextChecker.ContainsCjk(text).Should().BeFalse();
    }

    [Theory]
    [InlineData("Blue" + "Whale ERP")]
    [InlineData("the blue" + " whale system")]
    [InlineData("BLUE" + "-WHALE")]
    [InlineData("Blue" + "_Whale")]
    [InlineData("Lan" + "Wei DAL")]
    [InlineData("藍" + "微")]
    [InlineData("蓝" + "微")]
    public void ContainsForbiddenName_ReferenceSystemSpellings_AreDetected(string text)
    {
        OutputTextChecker.ContainsForbiddenName(text).Should().BeTrue();
    }

    [Theory]
    [InlineData("Blue button. Whale icon.")]
    [InlineData("MyERP Lan settings")]
    public void ContainsForbiddenName_UnrelatedWords_AreNotDetected(string text)
    {
        OutputTextChecker.ContainsForbiddenName(text).Should().BeFalse();
    }

    [Fact]
    public void Word_ForbiddenNameAndCjkInSameParagraph_ReportsBothCodes()
    {
        using var docx = Word(w =>
        {
            w.Heading(2, "1.5 References");
            w.Paragraph("Blue" + "Whale SRS 藍" + "微");
        });

        var issues = OutputTextChecker.CheckWord("MyERP_SRS.docx", docx);

        issues.Select(i => i.Code).Should().BeEquivalentTo([OutputTextChecker.CjkCode, OutputTextChecker.ForbiddenNameCode]);
        issues.Should().OnlyContain(i => i.Location!.File.Contains("1.5 References", StringComparison.Ordinal));
    }

    [Fact]
    public void Word_TextBeforeFirstHeadingAndDocumentTitle_AreChecked()
    {
        using var docx = Word(w => w.Paragraph("Cover 封面"), title: "Blue" + "Whale SRS");

        var issues = OutputTextChecker.CheckWord("MyERP_SDS.docx", docx);

        issues.Should().Contain(i => i.Code == OutputTextChecker.CjkCode && i.Location!.File.Contains("(cover)", StringComparison.Ordinal));
        issues.Should().Contain(i => i.Code == OutputTextChecker.ForbiddenNameCode && i.Location!.File.Contains("(document properties)", StringComparison.Ordinal));
    }

    [Fact]
    public void Word_PendingScreenshotOnlyInsideConfiguredSection_IsError()
    {
        using var docx = Word(w =>
        {
            w.Heading(3, "4.1.2 Database");
            w.Paragraph("[Pending] Table description (REQ_DS43 not defined).");
            w.Heading(2, "4.2 User Interface Design");
            w.Heading(5, "4.2.1.1.1 Login");
            w.Paragraph("[Pending] Actual system screenshot of Login.");
            w.Heading(5, "4.2.1.1.2 Home");
            w.Paragraph("[Pending] Actual system screenshot of Home.");
            w.Heading(2, "4.21 Other");
            w.Paragraph("[Pending] Something else.");
        });

        var issues = OutputTextChecker.CheckWord("MyERP_SDS.docx", docx, screenshotSection: "4.2");

        issues.Should().HaveCount(2).And.OnlyContain(i => i.Code == OutputTextChecker.PendingScreenshotCode && i.Severity == IssueSeverity.Error);
        issues.Select(i => i.Location!.File).Should().Contain(f => f.Contains("4.2.1.1.1 Login", StringComparison.Ordinal))
            .And.Contain(f => f.Contains("4.2.1.1.2 Home", StringComparison.Ordinal));
    }

    [Fact]
    public void Word_PendingWithoutConfiguredSection_IsNotReported()
    {
        using var docx = Word(w =>
        {
            w.Heading(2, "4.5 Prototype");
            w.Paragraph("[Pending] Prototype screenshot of Login.");
        });

        OutputTextChecker.CheckWord("MyERP_SRS.docx", docx).Should().BeEmpty();
    }

    [Fact]
    public void Workbook_CjkAndForbiddenNames_ReportSheetColumnAndCells()
    {
        using var xlsx = Workbook(
            new WorksheetContent("Functional", ["Requirement ID", "Description"], [
                ["REQ_F.1", "Create user 建立"],
                ["REQ_F.2", "English"],
                ["REQ_F.3", "Edit（修改）"]]),
            new WorksheetContent("Parity", ["Blue" + "Whale Item", "Status"], [["A", "Done"]]),
            new WorksheetContent("Clean", ["A"], [["B"]]));

        var issues = OutputTextChecker.CheckWorkbook("MyERP_Requirements.xlsx", xlsx);

        issues.Should().HaveCount(2).And.OnlyContain(i => i.Severity == IssueSeverity.Error);
        var cjk = issues.Single(i => i.Code == OutputTextChecker.CjkCode);
        cjk.Location!.File.Should().Contain("Functional").And.Contain("column B");
        cjk.Message.Should().Contain("2 cell(s)").And.Contain("B2").And.Contain("B4");
        var name = issues.Single(i => i.Code == OutputTextChecker.ForbiddenNameCode);
        name.Location!.File.Should().Contain("Parity").And.Contain("column A");
        name.Message.Should().Contain("A1");
    }

    [Fact]
    public void Workbook_CjkSheetName_IsError()
    {
        using var xlsx = Workbook(new WorksheetContent("需求", ["A"], []));

        OutputTextChecker.CheckWorkbook("MyERP_Requirements.xlsx", xlsx)
            .Should().ContainSingle(i => i.Code == OutputTextChecker.CjkCode && i.Location!.File.Contains("sheet name", StringComparison.Ordinal));
    }

    [Fact]
    public void ManyHits_MessageListsAtMostFivePositionsButFullCount()
    {
        using var docx = Word(w =>
        {
            w.Heading(5, "4.4.1.8 Settings");
            for (var i = 0; i < 12; i++)
            {
                w.Paragraph("設定 " + i);
            }
        });

        var issue = OutputTextChecker.CheckWord("MyERP_SRS.docx", docx).Should().ContainSingle().Subject;
        issue.Message.Should().Contain("12 paragraph(s)").And.Contain("…");
        issue.Message.Split(',').Length.Should().BeLessThanOrEqualTo(8);
    }

    [Fact]
    public void NullArguments_Throw()
    {
        FluentActions.Invoking(() => OutputTextChecker.CheckWord("x.docx", null!)).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => OutputTextChecker.CheckWorkbook("x.xlsx", null!)).Should().Throw<ArgumentNullException>();
    }
}
