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
}
