namespace MyERP.DocGen.Sources;

/// <summary>docgen 讀寫的 repo 路徑（MASTER_PROMPT 第 3 節）。</summary>
public sealed class RepositoryLayout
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
