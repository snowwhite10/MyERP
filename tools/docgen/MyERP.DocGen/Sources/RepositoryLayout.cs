namespace MyERP.DocGen.Sources;

/// <summary>docgen 讀寫的 repo 路徑（MASTER_PROMPT 第 3 節）。</summary>
public sealed partial class RepositoryLayout
{
    public RepositoryLayout(string root, string? outputDirectory = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        Root = Path.GetFullPath(root);
        OutputDirectory = outputDirectory is null
            ? Combine("docs/99-output")
            : Path.GetFullPath(Path.Combine(Root, outputDirectory));
    }

    public string Root { get; }

    public string ModulesDirectory => Combine("docs/02-modules");

    public string DocSourcesDirectory => Combine("docs/05-doc-sources");

    public string OutputDirectory { get; }

    public string ReferenceNotes => Combine("docs/00-management/reference-notes.md");

    public string Architecture => Combine("docs/01-architecture/architecture.md");

    public string ReferenceDirectory => Combine("docs/reference");

    /// <summary>Seeded real-system screenshots captured by tools/docgen/Capture-RealUiShots.ps1.</summary>
    public string UiShotsDirectory => Combine("docs/05-doc-sources/ui-shots/system");

    /// <summary>English light-theme real screenshot of an SRS 4.4 interface, or null when it has not been captured.</summary>
    public string? ActualScreenshot(string interfaceKey)
    {
        var path = Path.Combine(UiShotsDirectory, $"{interfaceKey}-normal-light-en.png");
        return File.Exists(path) ? path : null;
    }

    /// <summary>English dark-theme real screenshot (captured for important screens only), or null.</summary>
    public string? ActualDarkScreenshot(string interfaceKey)
    {
        var path = Path.Combine(UiShotsDirectory, $"{interfaceKey}-normal-dark-en.png");
        return File.Exists(path) ? path : null;
    }

    /// <summary>
    /// Interfaces that are not implemented in the system yet (WU-DOC-P1-SDS-ALL-SHOTS). SDS 4.2 embeds a marked
    /// wireframe captioned "Wireframe – planned interface"; every other interface must have a real screenshot.
    /// </summary>
    public string PlannedInterfacesFile => Combine("docs/05-doc-sources/ui-shots/planned-interfaces.md");

    /// <summary>Generated SRS 4.5 wireframe PNG of an interface (docs/99-output/prototypes).</summary>
    public string WireframeScreenshot(string interfaceKey) => Path.Combine(OutputDirectory, "prototypes", $"4.5.1.{interfaceKey}.png");

    /// <summary>Generated SDS 4.2 wireframe PNG of a planned interface; differs from the SRS 4.5 image by its planned mark.</summary>
    public string PlannedScreenshot(string interfaceKey) => Path.Combine(OutputDirectory, "prototypes", $"4.2.1.{interfaceKey}.png");

    /// <summary>Layout of an implemented screen (Capture-RealUiShots.ps1 -Layout), or null for the standard wireframe layout.</summary>
    public string? ScreenLayoutFile(string interfaceKey)
    {
        var path = Combine($"docs/05-doc-sources/ui-shots/layout/{interfaceKey}.json");
        return File.Exists(path) ? path : null;
    }

    /// <summary>Interface keys in the first column of the planned-interface table (for example <c>8.71</c>).</summary>
    public IReadOnlySet<string> PlannedInterfaces()
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        if (!File.Exists(PlannedInterfacesFile)) return keys;
        foreach (var line in File.ReadLines(PlannedInterfacesFile))
        {
            var match = PlannedRow().Match(line);
            if (match.Success) keys.Add(match.Groups[1].Value);
        }

        return keys;
    }

    /// <summary>Sub-functions and requirements of developed modules that are not developed yet (ADR-299).</summary>
    public string UndevelopedFunctionsFile => Combine("docs/05-doc-sources/undeveloped-functions.md");

    /// <summary>
    /// REQ_F IDs in the first column of the undeveloped-function table: a whole sub-function (<c>REQ_F4115.14</c>)
    /// or one requirement (<c>REQ_F4117.3.8</c>).
    /// </summary>
    public IReadOnlySet<string> UndevelopedFunctions()
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        if (!File.Exists(UndevelopedFunctionsFile)) return ids;
        foreach (var line in File.ReadLines(UndevelopedFunctionsFile))
        {
            var match = UndevelopedRow().Match(line);
            if (match.Success) ids.Add(match.Groups[1].Value);
        }

        return ids;
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"^\|\s*(REQ_F411\d+\.\d+(?:\.\d+)?)\s*\|", System.Text.RegularExpressions.RegexOptions.CultureInvariant)]
    private static partial System.Text.RegularExpressions.Regex UndevelopedRow();

    [System.Text.RegularExpressions.GeneratedRegex(@"^\|\s*(\d+\.\d+)\s*\|", System.Text.RegularExpressions.RegexOptions.CultureInvariant)]
    private static partial System.Text.RegularExpressions.Regex PlannedRow();

    public string Combine(string relative) => Path.GetFullPath(Path.Combine(Root, relative.Replace('/', Path.DirectorySeparatorChar)));

    /// <summary>repo 相對路徑（正斜線），用於報告與錯誤訊息。</summary>
    public string Relative(string path) => Path.GetRelativePath(Root, path).Replace('\\', '/');

    /// <summary>往上尋找含 MASTER_PROMPT.md 的目錄。</summary>
    public static RepositoryLayout Discover(string startDirectory)
    {
        var directory = new DirectoryInfo(startDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "MASTER_PROMPT.md")))
            {
                return new RepositoryLayout(directory.FullName);
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException($"Cannot find repository root (MASTER_PROMPT.md) from '{startDirectory}'.");
    }
}
