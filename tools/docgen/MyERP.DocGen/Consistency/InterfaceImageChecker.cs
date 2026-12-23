using System.Security.Cryptography;
using DocumentFormat.OpenXml.Packaging;
using MyERP.DocGen.Sources;
using MyERP.DocGen.Word;
using A = DocumentFormat.OpenXml.Drawing;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace MyERP.DocGen.Consistency;

/// <summary>
/// SRS 4.5 shows requirement-stage prototypes and SDS 4.2 the implemented screens, so no image may appear in both
/// (WU-DOC-P1-SRS-PROTO-ONLY, ADR-295). Images are compared by the SHA-256 of their embedded bytes.
/// </summary>
public static class InterfaceImageChecker
{
    public const string SharedImageCode = "OUTPUT_UI_IMAGE_SHARED";

    public static IReadOnlyList<SourceIssue> CheckDistinct(Stream srs, Stream sds, string srsName = "MyERP_SRS.docx", string sdsName = "MyERP_SDS.docx")
    {
        ArgumentNullException.ThrowIfNull(srs);
        ArgumentNullException.ThrowIfNull(sds);
        var design = Images(sds, "4.2").ToLookup(i => i.Hash, i => i.Heading, StringComparer.Ordinal);
        return Images(srs, "4.5")
            .Where(i => design.Contains(i.Hash))
            .Select(i => new SourceIssue(IssueSeverity.Error, SharedImageCode,
                $"The prototype image is identical to the {sdsName} image of '{design[i.Hash].First()}'; SRS 4.5 must show a wireframe and SDS 4.2 the real screen.",
                new SourceLocation($"{srsName} § {i.Heading}", 0)))
            .ToList();
    }

    /// <summary>Embedded images of one chapter: from its heading to the next heading of the same or a higher level.</summary>
    private static List<(string Hash, string Heading)> Images(Stream docx, string chapter)
    {
        using var document = WordprocessingDocument.Open(docx, false);
        var main = document.MainDocumentPart;
        var result = new List<(string, string)>();
        if (main?.Document?.Body is not { } body) return result;
        var styles = Enumerable.Range(1, 6).Select(ReferenceStyles.HeadingStyleId).ToHashSet(StringComparer.Ordinal);
        var heading = string.Empty;
        foreach (var paragraph in body.Descendants<W.Paragraph>())
        {
            if (paragraph.ParagraphProperties?.ParagraphStyleId?.Val?.Value is { } style && styles.Contains(style) && paragraph.InnerText.Length > 0)
            {
                heading = paragraph.InnerText;
            }

            if (!heading.StartsWith(chapter + " ", StringComparison.Ordinal) && !heading.StartsWith(chapter + ".", StringComparison.Ordinal)) continue;
            foreach (var blip in paragraph.Descendants<A.Blip>())
            {
                if (blip.Embed?.Value is not { } id) continue;
                using var stream = main.GetPartById(id).GetStream();
                result.Add((Convert.ToHexString(SHA256.HashData(stream)), heading));
            }
        }

        return result;
    }
}
