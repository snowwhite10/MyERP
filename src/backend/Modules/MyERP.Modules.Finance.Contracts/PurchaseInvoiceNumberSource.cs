namespace MyERP.Modules.Finance.Contracts;

/// <summary>FI-owned display port for PUR purchase invoice numbers. Missing or foreign IDs have no label.</summary>
public interface IFinancePurchaseInvoiceNumberSource
{
    Task<IReadOnlyDictionary<long, string>> GetInvoiceNumbersAsync(long companyId,
        IReadOnlyCollection<long> invoiceIds, CancellationToken cancellationToken = default);
}
