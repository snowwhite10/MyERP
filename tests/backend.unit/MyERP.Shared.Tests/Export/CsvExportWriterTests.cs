using System.Text;
using MyERP.Shared.Export;

namespace MyERP.Shared.Tests.Export;

public sealed class CsvExportWriterTests
{
    [Theory]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("plain", "plain")]
    [InlineData("  =1", "'  =1")]
    [InlineData("+1", "'+1")]
    [InlineData("-1", "'-1")]
    [InlineData("@x", "'@x")]
    [InlineData("\tx", "'\tx")]
    [InlineData("\rx", "\"'\rx\"")]
    [InlineData("=1,2", "\"'=1,2\"")]
    [InlineData("a\"b", "\"a\"\"b\"")]
    [InlineData("a\nb", "\"a\nb\"")]
    public void CellQuotesCsvAndNeutralizesFormulas(string? input, string expected) =>
        CsvExportWriter.Cell(input).Should().Be(expected);

    [Fact]
    public async Task WritesBomAndCrLfAndLeavesOutputOpen()
    {
        var token = TestContext.Current.CancellationToken;
        using var output = new MemoryStream();
        await using (var writer = await CsvExportWriter.OpenAsync(output, token))
        {
            await CsvExportWriter.WriteLineAsync(writer, "A,B", token);
            await CsvExportWriter.WriteLineAsync(writer, CsvExportWriter.Cell("=1,2"), token);
            await writer.FlushAsync(token);
        }

        output.CanWrite.Should().BeTrue();
        output.ToArray().Should().Equal(Encoding.UTF8.GetPreamble()
            .Concat(Encoding.UTF8.GetBytes("A,B\r\n\"'=1,2\"\r\n")));
    }

    [Fact]
    public async Task EmptyExportStillHasBomAndHeader()
    {
        var token = TestContext.Current.CancellationToken;
        using var output = new MemoryStream();
        await using (var writer = await CsvExportWriter.OpenAsync(output, token))
        {
            await CsvExportWriter.WriteLineAsync(writer, "Header", token);
            await writer.FlushAsync(token);
        }
        Encoding.UTF8.GetString(output.ToArray()).Should().Be("\uFEFFHeader\r\n");
    }
}
