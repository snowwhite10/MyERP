using System.Globalization;
using System.Runtime.InteropServices;

namespace MyERP.DocGen.Word;

/// <summary>Asks the installed Microsoft Word to lay out a document and returns its table of contents with page numbers.</summary>
public static class WordPagination
{
    /// <returns>The entries, or null when Word is not installed.</returns>
    public static IReadOnlyList<TocLine>? Read(string path)
    {
        if (!OperatingSystem.IsWindows() || Type.GetTypeFromProgID("Word.Application") is not { } type)
        {
            return null;
        }

        dynamic word = Activator.CreateInstance(type)!;
        try
        {
            word.Visible = false;
            word.DisplayAlerts = 0;
            // ConfirmConversions: false, ReadOnly: true, AddToRecentFiles: false.
            dynamic document = word.Documents.Open(Path.GetFullPath(path), false, true, false);
            dynamic contents = document.TablesOfContents.Item(1);
            contents.Update();
            // The table itself takes many pages, so number it again after it is in place.
            document.Repaginate();
            contents.UpdatePageNumbers();
            string text = contents.Range.Text;
            document.Close(0);
            return Parse(text);
        }
        finally
        {
            word.Quit(0);
            Marshal.FinalReleaseComObject(word);
        }
    }

    public static IReadOnlyList<TocLine> Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.Split('\r', StringSplitOptions.RemoveEmptyEntries).Select(line =>
        {
            var tab = line.LastIndexOf('\t');
            return tab > 0 && int.TryParse(line.AsSpan(tab + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var page)
                ? new TocLine(line[..tab], page)
                : throw new InvalidOperationException($"Unexpected table of contents line from Word: '{line}'.");
        }).ToList();
    }
}
