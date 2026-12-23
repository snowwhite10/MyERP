using System.Globalization;
using System.Net;
using System.Text;

namespace MyERP.DocGen.Word;

/// <summary>
/// 把 <c>usecase</c> 程式碼區塊排成 UML Use Case 圖的 SVG（ADR-292）：系統邊界方框、人形參與者、
/// 橢圓用例、實線關聯與 «extend» 虛線箭頭。版面固定，同一來源必得同一 SVG。
/// 每側的參與者與用例按來源次序由上而下排列，來源次序一致時連線不會交錯。
/// </summary>
public static class UseCaseDiagram
{
    private const double Width = 926;
    private const double LeftActorX = 58;
    private const double StubOffset = 54;
    private const double BoxLeft = 134;
    private const double LeftCaseX = 313;
    private const double RadiusX = 108;
    private const double RadiusY = 30;
    private const double RowHeight = 72;
    private const double FirstRowY = 98;
    private const double ActorSpacing = 112;
    private const int LabelCharacters = 24;

    private sealed record Actor(string Id, bool Right, string Label)
    {
        public double Y { get; set; }
    }

    private sealed record UseCase(string Id, bool Right, string Label, string? Note)
    {
        public double Y { get; set; }
    }

    private sealed record Relation(string From, string To);

    public static string ToSvg(string source)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        string? system = null;
        var actors = new List<Actor>();
        var cases = new List<UseCase>();
        var links = new List<Relation>();
        var extends = new List<Relation>();
        foreach (var line in source.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var words = line.Split(' ', 4, StringSplitOptions.RemoveEmptyEntries);
            switch (words)
            {
                case ["system", ..]:
                    system = line["system".Length..].Trim();
                    break;
                case ["actor", "left" or "right", var id, var label]:
                    actors.Add(new Actor(id, words[1] == "right", label));
                    break;
                case ["case", "left" or "right", var id, var label]:
                    var text = label.Split('|', 2, StringSplitOptions.TrimEntries);
                    cases.Add(new UseCase(id, words[1] == "right", text[0], text.Length > 1 ? text[1] : null));
                    break;
                case ["link", var actor, var useCase]:
                    links.Add(new Relation(actor, useCase));
                    break;
                case ["extend", var extension, var target]:
                    extends.Add(new Relation(extension, target));
                    break;
                default:
                    throw new InvalidDataException($"Unknown use case diagram line: {line}");
            }
        }

        if (string.IsNullOrEmpty(system) || !cases.Any(c => !c.Right))
        {
            throw new InvalidDataException("A use case diagram requires a system name and at least one left use case.");
        }

        var caseById = Index(cases, c => c.Id);
        var actorById = Index(actors, a => a.Id);
        foreach (var relation in links)
        {
            if (Find(actorById, relation.From).Right != Find(caseById, relation.To).Right)
                throw new InvalidDataException($"Actor and use case must be on the same side: {relation.From} {relation.To}");
        }
        foreach (var relation in extends)
        {
            if (!Find(caseById, relation.From).Right || Find(caseById, relation.To).Right)
                throw new InvalidDataException($"A right use case must extend a left use case: {relation.From} {relation.To}");
        }

        PlaceCases(cases, extends, caseById);
        var lastRow = cases.Max(c => c.Y);
        var bottom = Math.Max(PlaceActors(actors.Where(a => !a.Right), links, caseById, lastRow),
            PlaceActors(actors.Where(a => a.Right), links, caseById, lastRow));
        var boxBottom = Math.Max(lastRow + RadiusY + 22, bottom + 52);
        var height = boxBottom + 22;
        var singleColumn = cases.All(c => !c.Right);

        double CaseX(UseCase item) => item.Right ? Width - LeftCaseX : singleColumn ? Width / 2 : LeftCaseX;

        var svg = new StringBuilder();
        svg.Append(Invariant($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{Width}\" height=\"{height}\" viewBox=\"0 0 {Width} {height}\" font-family=\"Arial, Helvetica, sans-serif\" fill=\"#1f1f1f\">"));
        svg.Append("<defs><marker id=\"arrow\" viewBox=\"0 0 12 12\" refX=\"11\" refY=\"6\" markerWidth=\"11\" markerHeight=\"11\" orient=\"auto\"><path d=\"M1 1 L11 6 L1 11\" fill=\"none\" stroke=\"#444\" stroke-width=\"1.4\"/></marker></defs>");
        svg.Append(Invariant($"<rect width=\"{Width}\" height=\"{height}\" fill=\"#fff\"/>"));
        svg.Append(Invariant($"<rect x=\"{BoxLeft}\" y=\"12\" width=\"{Width - (2 * BoxLeft)}\" height=\"{boxBottom - 12}\" fill=\"#fafafa\" stroke=\"#333\" stroke-width=\"1.5\"/>"));
        svg.Append(Invariant($"<text x=\"{Width / 2}\" y=\"38\" text-anchor=\"middle\" font-size=\"17\" font-weight=\"bold\">{Encode(system)}</text>"));

        foreach (var relation in links)
        {
            var actor = actorById[relation.From];
            var useCase = caseById[relation.To];
            var side = actor.Right ? -1 : 1;
            var actorX = actor.Right ? Width - LeftActorX : LeftActorX;
            svg.Append(Invariant($"<polyline points=\"{actorX + (side * 20)},{actor.Y} {actorX + (side * StubOffset)},{actor.Y} {CaseX(useCase) - (side * RadiusX)},{useCase.Y}\" fill=\"none\" stroke=\"#444\" stroke-width=\"1.3\"/>"));
        }

        foreach (var relation in extends)
        {
            var from = caseById[relation.From];
            var to = caseById[relation.To];
            double x1 = CaseX(from) - RadiusX, x2 = CaseX(to) + RadiusX;
            svg.Append(Invariant($"<line x1=\"{x1}\" y1=\"{from.Y}\" x2=\"{x2}\" y2=\"{to.Y}\" stroke=\"#444\" stroke-width=\"1.3\" stroke-dasharray=\"6 4\" marker-end=\"url(#arrow)\"/>"));
        }

        // 一個用例延伸多個用例時只標一次，避免標籤重疊；標籤畫在全部虛線之後。
        foreach (var group in extends.GroupBy(r => r.From))
        {
            var from = caseById[group.Key];
            var y = (from.Y + group.Average(r => caseById[r.To].Y)) / 2;
            var x = Width / 2;
            if (group.Count() == 1) y -= 8;
            else
            {
                x += 12;
                y += 4;
                svg.Append(Invariant($"<rect x=\"{x - 30}\" y=\"{y - 12}\" width=\"60\" height=\"16\" fill=\"#fafafa\"/>"));
            }
            svg.Append(Invariant($"<text x=\"{x}\" y=\"{y}\" text-anchor=\"middle\" font-size=\"12\">«extend»</text>"));
        }

        foreach (var item in cases)
        {
            svg.Append(Invariant($"<ellipse cx=\"{CaseX(item)}\" cy=\"{item.Y}\" rx=\"{RadiusX}\" ry=\"{RadiusY}\" fill=\"{(item.Right ? "#fff7e6" : "#e6f4ff")}\" stroke=\"#333\" stroke-width=\"1.3\"/>"));
            var lines = Wrap(item.Label, LabelCharacters);
            if (lines.Count > (item.Note is null ? 3 : 2))
                throw new InvalidDataException($"Use case label is too long: {item.Label}");
            var size = lines.Count > 2 ? 13 : 14.5;
            var pitch = size + 1.5;
            var top = item.Y - (((lines.Count + (item.Note is null ? 0 : 1)) - 1) * pitch / 2) + (size * 0.35);
            for (var i = 0; i < lines.Count; i++)
                svg.Append(Invariant($"<text x=\"{CaseX(item)}\" y=\"{top + (i * pitch)}\" text-anchor=\"middle\" font-size=\"{size}\">{Encode(lines[i])}</text>"));
            if (item.Note is not null)
                svg.Append(Invariant($"<text x=\"{CaseX(item)}\" y=\"{top + (lines.Count * pitch)}\" text-anchor=\"middle\" font-size=\"11.5\" fill=\"#595959\">{Encode(item.Note)}</text>"));
        }

        foreach (var actor in actors)
        {
            var x = actor.Right ? Width - LeftActorX : LeftActorX;
            svg.Append(Invariant($"<g fill=\"none\" stroke=\"#1f1f1f\" stroke-width=\"1.8\"><circle cx=\"{x}\" cy=\"{actor.Y - 17}\" r=\"9\" fill=\"#fff\"/><path d=\"M{x} {actor.Y - 8} V{actor.Y + 14} M{x - 16} {actor.Y} H{x + 16} M{x} {actor.Y + 14} L{x - 13} {actor.Y + 32} M{x} {actor.Y + 14} L{x + 13} {actor.Y + 32}\"/></g>"));
            var lines = Wrap(actor.Label, 13);
            for (var i = 0; i < lines.Count; i++)
                svg.Append(Invariant($"<text x=\"{x}\" y=\"{actor.Y + 48 + (i * 15)}\" text-anchor=\"middle\" font-size=\"13.5\" font-weight=\"bold\">{Encode(lines[i])}</text>"));
        }

        return svg.Append("</svg>").ToString();
    }

    private static void PlaceCases(List<UseCase> cases, List<Relation> extends, Dictionary<string, UseCase> byId)
    {
        var left = cases.Where(c => !c.Right).ToList();
        for (var i = 0; i < left.Count; i++) left[i].Y = FirstRowY + (i * RowHeight);

        // 延伸用例對齊其基本用例；其餘右側用例排在最下方，沒有延伸用例時置中。
        var next = FirstRowY;
        var right = cases.Where(c => c.Right).ToList();
        var extensions = right.Where(c => extends.Any(e => e.From == c.Id)).ToList();
        foreach (var item in extensions)
        {
            item.Y = Math.Max(next, extends.Where(e => e.From == item.Id).Average(e => byId[e.To].Y));
            next = item.Y + RowHeight;
        }

        var others = right.Except(extensions).ToList();
        var spare = left[^1].Y - ((others.Count - 1) * RowHeight);
        var start = extensions.Count > 0 ? spare : (FirstRowY + spare) / 2;
        foreach (var item in others)
        {
            item.Y = Math.Max(next, start);
            next = item.Y + RowHeight;
            start = next;
        }
    }

    /// <returns>最低參與者的 Y。</returns>
    private static double PlaceActors(IEnumerable<Actor> side, List<Relation> links, Dictionary<string, UseCase> byId, double lastRow)
    {
        var actors = side.ToList();
        if (actors.Count == 0) return 0;
        foreach (var actor in actors)
        {
            var linked = links.Where(l => l.From == actor.Id).Select(l => byId[l.To].Y).ToList();
            if (linked.Count == 0) throw new InvalidDataException($"Actor has no use case: {actor.Id}");
            actor.Y = linked.Average();
        }

        // 先由下而上騰出空間，再由上而下保證最小間距。
        actors[^1].Y = Math.Min(actors[^1].Y, Math.Max(lastRow, FirstRowY));
        for (var i = actors.Count - 2; i >= 0; i--) actors[i].Y = Math.Min(actors[i].Y, actors[i + 1].Y - ActorSpacing);
        actors[0].Y = Math.Max(actors[0].Y, 60);
        for (var i = 1; i < actors.Count; i++) actors[i].Y = Math.Max(actors[i].Y, actors[i - 1].Y + ActorSpacing);
        return actors[^1].Y;
    }

    private static List<string> Wrap(string text, int limit)
    {
        var lines = new List<string>();
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (lines.Count > 0 && lines[^1].Length + word.Length + 1 <= limit) lines[^1] += " " + word;
            else lines.Add(word);
        }
        return lines;
    }

    private static Dictionary<string, T> Index<T>(List<T> items, Func<T, string> id)
    {
        var result = new Dictionary<string, T>(StringComparer.Ordinal);
        foreach (var item in items)
        {
            if (!result.TryAdd(id(item), item)) throw new InvalidDataException($"Duplicate use case diagram ID: {id(item)}");
        }
        return result;
    }

    private static T Find<T>(Dictionary<string, T> items, string id) =>
        items.TryGetValue(id, out var item) ? item : throw new InvalidDataException($"Unknown use case diagram ID: {id}");

    private static string Encode(string text) => WebUtility.HtmlEncode(text);

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
