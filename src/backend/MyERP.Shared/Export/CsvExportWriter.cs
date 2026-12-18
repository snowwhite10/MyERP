using System.Text;

namespace MyERP.Shared.Export;

/// <summary>Common RFC 4180 text cells and UTF-8 BOM CSV streaming.</summary>
public static class CsvExportWriter
{
    public static string Cell(string? value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        var first = value.AsSpan().TrimStart(' ');
        if (!first.IsEmpty && "=+-@\t\r".Contains(first[0])) value = "'" + value;
        return value.ContainsAny([',', '"', '\r', '\n']) ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
    }

    /// <summary>Writes one BOM and opens a writer that leaves the response stream open.</summary>
    public static async Task<StreamWriter> OpenAsync(Stream output, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(output);
        await output.WriteAsync(Encoding.UTF8.GetPreamble(), token);
        return new StreamWriter(output, new UTF8Encoding(false), leaveOpen: true);
    }

    public static Task WriteLineAsync(StreamWriter writer, string line, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(line);
        return writer.WriteAsync((line + "\r\n").AsMemory(), token);
    }
}
