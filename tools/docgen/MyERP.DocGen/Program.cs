using System.Text;
using MyERP.DocGen.Consistency;
using MyERP.DocGen.Excel;
using MyERP.DocGen.Generation;
using MyERP.DocGen.Schema;
using MyERP.DocGen.Sources;
using MyERP.DocGen.Word;
using MyERP.Shared.Time;

namespace MyERP.DocGen;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        if (args.Contains("--help", StringComparer.Ordinal))
        {
            Console.WriteLine("Usage: dotnet run --project tools/docgen/MyERP.DocGen -- [--root PATH] [--output DIRECTORY] [--connection CONNECTION_STRING]");
            return 0;
        }

        string? root = null;
        string? output = null;
        string? connection = null;
        for (var i = 0; i < args.Length; i++)
        {
            if (i + 1 >= args.Length)
            {
                Console.Error.WriteLine($"Missing value for {args[i]}.");
                return 2;
            }

            switch (args[i])
            {
                case "--root": root = args[++i]; break;
                case "--output": output = args[++i]; break;
                case "--connection": connection = args[++i]; break;
                default:
                    Console.Error.WriteLine($"Unknown option: {args[i]}");
                    return 2;
            }
        }

        try
        {
            var repositoryRoot = root is null
                ? RepositoryLayout.Discover(Environment.CurrentDirectory).Root
                : root;
            if (output is not null && string.IsNullOrWhiteSpace(output))
            {
                throw new ArgumentException("--output requires a non-empty directory.");
            }
            var layout = new RepositoryLayout(repositoryRoot, output);
            // Undeveloped modules, interfaces and functions stay out of SRS, SDS and the workbook (MASTER_PROMPT 15.1 v1.17, ADR-299).
            var allRequirements = new RequirementSourceLoader(layout).Load();
            var requirements = DocumentScope.Documented(allRequirements, layout.PlannedInterfaces(), layout.UndevelopedFunctions());
            var schema = connection is null
                ? DatabaseSchema.Unavailable("no --connection supplied")
                : await new SqlServerSchemaSource(connection).ReadAsync(CancellationToken.None);
            schema = DocumentScope.DocumentedSchema(schema, allRequirements, requirements);
            var clock = new SystemClock(TimeProvider.System, TimeSpan.FromHours(8));
            var context = new GenerationContext(layout, requirements, schema, clock.Today);
            Directory.CreateDirectory(layout.OutputDirectory);
            var prototypeDirectory = Path.Combine(layout.OutputDirectory, "prototypes");
            var prototypePages = PrototypePages.Generate(requirements, prototypeDirectory, schema,
                key => layout.ScreenLayoutFile(key) is { } file ? ScreenLayout.Load(file) : null, layout.PlannedInterfaces());
            PrototypeScreenshots.Render(layout, prototypeDirectory, prototypePages.Count);

            var srsPath = Path.Combine(layout.OutputDirectory, SrsGenerator.FileName);
            DocumentResult srs;
            using (var stream = File.Create(srsPath))
            {
                srs = SrsGenerator.Generate(context, stream, srsPath);
            }

            var sdsPath = Path.Combine(layout.OutputDirectory, SdsGenerator.FileName);
            DocumentResult sds;
            using (var stream = File.Create(sdsPath))
            {
                sds = SdsGenerator.Generate(context, stream, sdsPath);
            }

            var workbookPath = Path.Combine(layout.OutputDirectory, RequirementsWorkbook.FileName);
            using (var stream = File.Create(workbookPath))
            {
                RequirementsWorkbook.Generate(context, stream);
            }

            var issues = ConsistencyChecker.Check(new ConsistencyInput(requirements, schema, srs, sds)).ToList();
            using (var stream = File.OpenRead(srsPath))
            {
                issues.AddRange(OutputTextChecker.CheckWord(SrsGenerator.FileName, stream, screenshotSection: "4.5"));
            }

            using (var stream = File.OpenRead(sdsPath))
            {
                issues.AddRange(OutputTextChecker.CheckWord(SdsGenerator.FileName, stream, screenshotSection: "4.2"));
            }

            using (var stream = File.OpenRead(workbookPath))
            {
                issues.AddRange(OutputTextChecker.CheckWorkbook(RequirementsWorkbook.FileName, stream));
            }
            using (var srsStream = File.OpenRead(srsPath))
            using (var sdsStream = File.OpenRead(sdsPath))
            {
                issues.AddRange(InterfaceImageChecker.CheckDistinct(srsStream, sdsStream));
            }

            // After the text checks, so that headings repeated in the table of contents are not reported twice.
            string[] documents = [srsPath, sdsPath];
            var contents = await Task.WhenAll(documents.Select(path => Task.Run(() => WordPagination.Read(path))));
            foreach (var (path, entries) in documents.Zip(contents))
            {
                if (entries is { } lines)
                {
                    using var stream = File.Open(path, FileMode.Open, FileAccess.ReadWrite);
                    TableOfContentsPages.Apply(stream, lines);
                }
                else
                {
                    issues.Add(new SourceIssue(IssueSeverity.Warning, "TOC_NOT_PAGINATED",
                        $"{Path.GetFileName(path)}: Microsoft Word is not installed, so the table of contents has no page numbers."));
                }
            }

            var reportPath = Path.Combine(layout.OutputDirectory, ConsistencyReport.FileName);
            File.WriteAllText(reportPath, ConsistencyReport.Render(requirements, issues, clock.Today, schema.Source), new UTF8Encoding(false));
            Console.WriteLine($"Generated SRS, SDS, workbook, HTML prototypes, PNG screenshots and consistency report in {layout.Relative(layout.OutputDirectory)}; errors: {issues.Count(i => i.Severity == IssueSeverity.Error)}, warnings: {issues.Count(i => i.Severity == IssueSeverity.Warning)}.");
            return issues.Any(i => i.Severity == IssueSeverity.Error) ? 1 : 0;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or System.Runtime.InteropServices.COMException or Microsoft.Data.SqlClient.SqlException)
        {
            Console.Error.WriteLine(exception.Message);
            return 2;
        }
    }
}
