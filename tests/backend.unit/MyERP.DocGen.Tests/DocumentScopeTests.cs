using MyERP.DocGen.Schema;
using MyERP.DocGen.Sources;

namespace MyERP.DocGen.Tests;

/// <summary>ADR-299 / ADR-308: what stays out of the SRS, SDS and workbook.</summary>
public sealed class DocumentScopeTests
{
    private static readonly SourceLocation At = new("FI/x.md", 1);
    private static readonly HashSet<string> NoPlanned = [];
    private static readonly HashSet<string> Undeveloped = ["REQ_F4115.2"];

    private static RequirementSet Source()
    {
        var set = new RequirementSet();
        set.Interfaces.Add(new InterfaceDefinition(5, 1, "Journal Interface", ["REQ_F4115.1.1"], At));
        set.Functional.Add(new FunctionalRequirement("REQ_F4115.1.1", 5, 1, 1, "1.0", "d", "a", "c", At));
        set.Functional.Add(new FunctionalRequirement("REQ_F4115.2.1", 5, 2, 1, "1.0", "d", "a", "c", At));
        set.DataStructures.Add(Table(1, "gl_journal", "REQ_F4115.1.1", "REQ_F4115.2.1"));
        set.DataStructures.Add(Table(2, "sys_lock"));
        set.DataStructures.Add(Table(3, "fa_asset", "REQ_F4115.2.1"));
        return set;
    }

    private static DataStructureRequirement Table(int number, string name, params string[] related) =>
        new($"REQ_DS43.{number}", number, "1.0", name, "d", "a", related, At);

    private static DatabaseSchema Database(params string[] tables) =>
        new(true, "test", [.. tables.Select(t => new TableSchema(t, []))]);

    [Fact]
    public void Documented_DropsOnlyTablesThatServeNothingButUndevelopedRequirements()
    {
        var documented = DocumentScope.Documented(Source(), NoPlanned, Undeveloped);

        documented.DataStructures.Select(d => d.TableName).Should().Equal("gl_journal", "sys_lock");
        documented.DataStructures[0].RelatedFunctions.Should().Equal("REQ_F4115.1.1");
    }

    [Fact]
    public void Documented_KeepsEveryTableWhenNothingIsUndeveloped() =>
        DocumentScope.Documented(Source(), NoPlanned).DataStructures.Should().HaveCount(3);

    [Fact]
    public void DocumentedSchema_OmitsTheSameTablesButStillReportsUndocumentedOnes()
    {
        var all = Source();
        var documented = DocumentScope.Documented(all, NoPlanned, Undeveloped);

        var schema = DocumentScope.DocumentedSchema(Database("gl_journal", "sys_lock", "FA_ASSET", "new_table"), all, documented);

        schema.Tables.Select(t => t.Name).Should().Equal("gl_journal", "sys_lock", "new_table");
        schema.IsAvailable.Should().BeTrue();
    }

    [Fact]
    public void DocumentedSchema_StaysUnavailableWithoutConnection() =>
        DocumentScope.DocumentedSchema(DatabaseSchema.Unavailable("none"), Source(), Source()).IsAvailable.Should().BeFalse();
}
