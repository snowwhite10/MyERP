using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using MyERP.DocGen.Sources;

namespace MyERP.DocGen.Word;

public interface IUseCaseRenderer
{
    byte[] RenderPng(string source);
}

/// <summary>用 repo 內固定版本的 Playwright Chromium 把 Use Case SVG 轉為 PNG（離線，ADR-292）。</summary>
public sealed class UseCaseRenderer(RepositoryLayout layout) : IUseCaseRenderer
{
    public byte[] RenderPng(string source)
    {
        var svg = UseCaseDiagram.ToSvg(source);
        var e2e = Path.Combine(layout.Root, "tests", "e2e");
        var script = Path.Combine(e2e, "render-svg.mjs");
        var version = File.ReadAllText(Path.Combine(layout.Root, ".nvmrc"), Encoding.UTF8).Trim().TrimStart('v');
        var node = Path.Combine(layout.Root, ".tools", $"node-v{version}-win-x64", "node.exe");
        var browsers = Path.Combine(layout.Root, ".tools", "ms-playwright");
        if (!File.Exists(node) || !File.Exists(script) || !Directory.Exists(browsers) ||
            !Directory.Exists(Path.Combine(e2e, "node_modules", "playwright")))
        {
            throw new InvalidOperationException("Use case rendering requires tests/e2e npm ci and Playwright Chromium (see tools/docgen/README.md).");
        }

        // lockfile 固定 Playwright，Playwright 固定 Chromium 版本。
        var fingerprint = "usecase:" + Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(e2e, "package-lock.json"))))
            + ":" + Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(script))) + ":" + version;
        var cache = new MermaidImageCache(Path.Combine(layout.Root, ".tools", "docgen-mermaid-cache"));
        return cache.GetOrRender(svg, fingerprint, () => RenderUncached(svg, e2e, script, node, browsers));
    }

    private static byte[] RenderUncached(string svg, string e2e, string script, string node, string browsers)
    {
        var temporary = Path.Combine(Path.GetTempPath(), "myerp-usecase-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temporary);
        try
        {
            var input = Path.Combine(temporary, "diagram.svg");
            var output = Path.Combine(temporary, "diagram.png");
            File.WriteAllText(input, svg, new UTF8Encoding(false));
            var start = new ProcessStartInfo(node)
            {
                WorkingDirectory = e2e,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            start.Environment["PLAYWRIGHT_BROWSERS_PATH"] = browsers;
            foreach (var argument in new[] { script, input, output }) start.ArgumentList.Add(argument);
            using var process = Process.Start(start) ?? throw new IOException("Could not start use case renderer.");
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(60_000))
            {
                process.Kill(entireProcessTree: true);
                throw new IOException("Use case rendering timed out after 60 seconds.");
            }
            Task.WaitAll(stdout, stderr);
            if (process.ExitCode != 0 || !File.Exists(output))
            {
                throw new InvalidDataException($"Use case rendering failed: {stderr.Result.Trim()}");
            }

            return File.ReadAllBytes(output);
        }
        finally
        {
            Directory.Delete(temporary, recursive: true);
        }
    }
}
