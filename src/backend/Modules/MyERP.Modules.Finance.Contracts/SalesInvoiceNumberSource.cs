namespace MyERP.Modules.Finance.Contracts;

/// <summary>
/// FI-owned display port for SD invoice document numbers (WU-FI-SETTLE-BANNER, ADR-279). SD implements it over its own
/// <c>sal_invoice</c> rows so FI screens can label posted receivables by invoice number without reading <c>sal_</c>
/// tables. Only the given company's invoices are returned; missing or foreign IDs are simply absent from the result.
/// Labels are for display only — FI never uses them for posting decisions.
/// </summary>
public interface IFinanceSalesInvoiceNumberSource
{
    Task<IReadOnlyDictionary<long, string>> GetInvoiceNumbersAsync(long companyId, IReadOnlyCollection<long> invoiceIds,
        CancellationToken cancellationToken = default);
}
