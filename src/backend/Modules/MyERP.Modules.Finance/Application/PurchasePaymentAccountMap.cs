namespace MyERP.Modules.Finance.Application;

/// <summary>
/// FI account mapping for purchase payments and payment write-offs (BR-FI-042, BR-FI-046; ADR-251). The version must equal
/// the one the GL posting path reads for <c>FI/PurchasePayment</c> and <c>FI/PaymentWriteOff</c> through
/// <see cref="IGlPostingMappingVersionSource"/>. The bank credit account is not here: it is the MD fund account's ledger account.
/// </summary>
public sealed record PurchasePaymentAccountMap(int MappingVersion, string UnappliedPaymentAccountCode, string PayableAccountCode);

/// <summary>Reads the company's current purchase payment account map; null means no usable mapping (422).</summary>
public interface IPurchasePaymentAccountMapSource
{
    Task<PurchasePaymentAccountMap?> ReadAsync(long companyId, CancellationToken cancellationToken);
}
