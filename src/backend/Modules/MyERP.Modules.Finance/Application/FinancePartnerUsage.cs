using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.Modules.Finance.Application;

/// <summary>
/// Reports to MD that a customer is referenced by FI data of the current company, so MD refuses to delete it
/// (ADR-309): active credit limits, posted receivables, live collection documents and posted collection receipts.
/// Settlements always refer to a receipt. A deactivated credit limit is history only and does not count; the
/// permanent credit lock row (ar_credit_key) is not a reference either.
/// </summary>
public sealed class FinanceCustomerUsage(MyErpDbContext db) : ICustomerUsage
{
    public async Task<bool> IsUsedAsync(long customerId, CancellationToken cancellationToken = default) =>
        customerId > 0
        && (await db.Set<CreditLimit>().AnyAsync(x => x.CustomerId == customerId && x.Status == CreditLimitStatus.Active, cancellationToken)
            || await db.Set<PostedReceivable>().AnyAsync(x => x.CustomerId == customerId, cancellationToken)
            || await db.Set<CollectionReceiptDocument>().AnyAsync(x => x.CustomerId == customerId, cancellationToken)
            || await db.Set<CollectionReceipt>().AnyAsync(x => x.CustomerId == customerId, cancellationToken));
}

/// <summary>
/// Reports to MD that a supplier is referenced by FI data of the current company, so MD refuses to delete it
/// (ADR-309): posted payables, live purchase credit and payment documents, and their permanent posted sources.
/// Settlements always refer to a posted payment.
/// </summary>
public sealed class FinanceSupplierUsage(MyErpDbContext db) : ISupplierUsage
{
    public async Task<bool> IsUsedAsync(long supplierId, CancellationToken cancellationToken = default) =>
        supplierId > 0
        && (await db.Set<PostedPayable>().AnyAsync(x => x.SupplierId == supplierId, cancellationToken)
            || await db.Set<PurchaseCreditDocument>().AnyAsync(x => x.SupplierId == supplierId, cancellationToken)
            || await db.Set<PurchaseCreditSource>().AnyAsync(x => x.SupplierId == supplierId, cancellationToken)
            || await db.Set<PurchasePaymentDocument>().AnyAsync(x => x.SupplierId == supplierId, cancellationToken)
            || await db.Set<PurchasePaymentSource>().AnyAsync(x => x.SupplierId == supplierId, cancellationToken));
}
