using Microsoft.EntityFrameworkCore;

namespace MyERP.IntegrationTests.Database;

/// <summary>WU-FI-003e2 real SQL guard for the FI-owned purchase-credit Draft foundation.</summary>
public sealed class FinancePurchaseCreditDraftSchemaTests(TestDatabase database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task FI_AP_CREDIT_012_DraftHeaderAndLinesHaveCompanyKeysAndConstraints()
    {
        await using var db = database.CreateRawContext();
        var tables = await db.Database.SqlQueryRaw<string>(
            "SELECT [name] AS [Value] FROM sys.tables WHERE [name] IN ('ap_purchase_credit_doc', 'ap_purchase_credit_doc_line')")
            .ToListAsync(Ct);
        Assert.Contains("ap_purchase_credit_doc", tables);
        Assert.Contains("ap_purchase_credit_doc_line", tables);

        var indexes = await db.Database.SqlQueryRaw<string>(
            "SELECT [name] AS [Value] FROM sys.indexes WHERE [object_id] IN " +
            "(OBJECT_ID('dbo.ap_purchase_credit_doc'), OBJECT_ID('dbo.ap_purchase_credit_doc_line'))")
            .ToListAsync(Ct);
        Assert.Contains("ux_ap_purchase_credit_doc_company_id_document_no", indexes);
        Assert.Contains("ux_ap_purchase_credit_doc_line_company_id_credit_doc_id_payable_id", indexes);
        Assert.Contains("ux_ap_purchase_credit_doc_line_company_id_credit_doc_id_line_no", indexes);

        var checks = await db.Database.SqlQueryRaw<string>(
            "SELECT [name] AS [Value] FROM sys.check_constraints WHERE [parent_object_id] IN " +
            "(OBJECT_ID('dbo.ap_purchase_credit_doc'), OBJECT_ID('dbo.ap_purchase_credit_doc_line'))")
            .ToListAsync(Ct);
        Assert.Contains("ck_ap_purchase_credit_doc_total", checks);
        Assert.Contains("ck_ap_purchase_credit_doc_line_amount", checks);
        Assert.Contains("ck_ap_purchase_credit_doc_deleted", checks);
    }

    [Fact]
    public async Task FI_AP_CREDIT_021_PostedEvidenceHasCompanyKeysUniquenessAndImmutableTriggers()
    {
        await using var db = database.CreateRawContext();
        var tables = await db.Database.SqlQueryRaw<string>(
            "SELECT [name] AS [Value] FROM sys.tables WHERE [name] IN ('ap_purchase_credit_source', 'ap_purchase_credit_allocation')")
            .ToListAsync(Ct);
        Assert.Contains("ap_purchase_credit_source", tables);
        Assert.Contains("ap_purchase_credit_allocation", tables);

        var indexes = await db.Database.SqlQueryRaw<string>(
            "SELECT [name] AS [Value] FROM sys.indexes WHERE [object_id] IN " +
            "(OBJECT_ID('dbo.ap_purchase_credit_source'), OBJECT_ID('dbo.ap_purchase_credit_allocation'))")
            .ToListAsync(Ct);
        Assert.Contains("ux_ap_purchase_credit_source_company_id_document_id", indexes);
        Assert.Contains("ux_ap_purchase_credit_source_company_id_gl_journal_id", indexes);
        Assert.Contains("ux_ap_purchase_credit_allocation_company_id_source_id_payable_id", indexes);

        var checks = await db.Database.SqlQueryRaw<string>(
            "SELECT [name] AS [Value] FROM sys.check_constraints WHERE [parent_object_id] IN " +
            "(OBJECT_ID('dbo.ap_purchase_credit_source'), OBJECT_ID('dbo.ap_purchase_credit_allocation'))")
            .ToListAsync(Ct);
        Assert.Contains("ck_ap_purchase_credit_source_refs", checks);
        Assert.Contains("ck_ap_purchase_credit_source_amount", checks);
        Assert.Contains("ck_ap_purchase_credit_allocation_amount", checks);

        var triggers = await db.Database.SqlQueryRaw<string>(
            "SELECT [name] AS [Value] FROM sys.triggers WHERE [parent_id] IN " +
            "(OBJECT_ID('dbo.ap_purchase_credit_source'), OBJECT_ID('dbo.ap_purchase_credit_allocation'))")
            .ToListAsync(Ct);
        Assert.Contains("tr_ap_purchase_credit_source_immutable", triggers);
        Assert.Contains("tr_ap_purchase_credit_allocation_immutable", triggers);

        var foreignKeys = await db.Database.SqlQueryRaw<string>(
            "SELECT [name] AS [Value] FROM sys.foreign_keys WHERE [parent_object_id] IN " +
            "(OBJECT_ID('dbo.ap_purchase_credit_source'), OBJECT_ID('dbo.ap_purchase_credit_allocation'))")
            .ToListAsync(Ct);
        Assert.Contains("fk_ap_purchase_credit_source_ap_purchase_credit_doc_company_id_document_id", foreignKeys);
        Assert.Contains("fk_ap_purchase_credit_allocation_ap_purchase_credit_source_company_id_source_id", foreignKeys);
        Assert.Contains("fk_ap_purchase_credit_allocation_ap_posted_payable_company_id_payable_id", foreignKeys);
    }

    [Fact]
    public async Task FI_AP_CREDIT_027_PostedEvidenceRejectsInvalidAmountAndMissingCompanyReferences()
    {
        await using var db = database.CreateRawContext();
        const string insert = """
            INSERT INTO dbo.ap_purchase_credit_source
                (company_id, document_id, document_version, supplier_id, gl_journal_id,
                 business_date, currency, total_base_amount, fingerprint, created_at, created_by, version)
            VALUES (9223372036854775807, 9223372036854775807, 1, 1, 9223372036854775807,
                    '2026-12-15', 'CNY', {0}, 'schema-guard', '2026-12-15', 1, 1)
            """;

        var invalidAmount = await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(
            () => db.Database.ExecuteSqlRawAsync(insert, [0m], Ct));
        Assert.Equal(547, invalidAmount.Number);

        var missingReferences = await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(
            () => db.Database.ExecuteSqlRawAsync(insert, [1m], Ct));
        Assert.Equal(547, missingReferences.Number);
    }
}
