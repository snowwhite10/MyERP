using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.Modules.Finance.Application;

/// <summary>
/// Reports to MD that a fund account is referenced by FI data of the current company, so MD refuses to delete it:
/// posted sales collection receipts (<c>ar_collection_receipt.bank_account_id</c>; BR-FI-155, ADR-124), live other
/// payment documents and their permanent posted sources (WU-FI-008b1, ADR-212) and, since WU-FI-007b1 (ADR-259), live
/// other collection documents and their posted sources. FI stores the stable MD ID, so matching is by ID and the code
/// is ignored; deactivation stays allowed. Only FI tables are read; the company query filter scopes the lookup and
/// receipts/sources exist only once posted (a rolled-back or rejected posting leaves none).
/// </summary>
public sealed class FinanceFundAccountUsage(MyErpDbContext db) : IFundAccountUsage
{
    public async Task<bool> IsInUseAsync(long fundAccountId, string fundAccountCode, CancellationToken token = default) =>
        fundAccountId > 0
        && (await db.Set<CollectionReceipt>().AnyAsync(x => x.BankAccountId == fundAccountId, token)
            || await db.Set<OtherPaymentDocument>().AnyAsync(x => x.BankAccountId == fundAccountId, token)
            || await db.Set<OtherPaymentSource>().AnyAsync(x => x.BankAccountId == fundAccountId, token)
            || await db.Set<OtherCollectionDocument>().AnyAsync(x => x.BankAccountId == fundAccountId, token)
            || await db.Set<OtherCollectionSource>().AnyAsync(x => x.BankAccountId == fundAccountId, token));
}
