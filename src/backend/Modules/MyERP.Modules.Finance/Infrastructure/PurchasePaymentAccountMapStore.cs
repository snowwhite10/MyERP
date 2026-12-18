using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Application;
using MyERP.Modules.Finance.Contracts;
using MyERP.Modules.Finance.Domain;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.Modules.Finance.Infrastructure;

/// <summary>
/// WU-FI-006a4a（ADR-251）：採購付款／付款核銷科目映射的正式來源。同一型別實作 <see cref="IPurchasePaymentAccountMapSource"/>
/// 與 GL 的 <c>FI/PurchasePayment</c> <see cref="IGlPostingMappingVersionSource"/>；<c>FI/PaymentWriteOff</c> 由
/// <see cref="PaymentWriteOffMappingVersionSource"/> 委派本類讀同一列。經 scoped DbContext 讀取，自動加入呼叫者交易；
/// 目前公司以外的 ID 一律視為沒有映射（null／0，封閉失敗）。不快取。
/// </summary>
public sealed class PurchasePaymentAccountMapStore(MyErpDbContext db)
    : IPurchasePaymentAccountMapSource, IGlPostingMappingVersionSource
{
    /// <summary>GL 來源模組代碼：付款與核銷是 FI 自有單據（BR-FI-042、BR-FI-046）。</summary>
    public const string PaymentSourceModule = FinanceModuleContracts.ModuleCode;

    /// <summary>GL 來源類型（與 <see cref="PurchasePaymentSource.PaymentType"/> 同名）。</summary>
    public const string PaymentType = PurchasePaymentSource.PaymentType;

    public string SourceModule => PaymentSourceModule;

    public string SourceType => PaymentType;

    public async Task<PurchasePaymentAccountMap?> ReadAsync(long companyId, CancellationToken cancellationToken)
    {
        var row = await FindAsync(companyId, cancellationToken);
        return row is null
            ? null
            : new PurchasePaymentAccountMap(row.Version, row.UnappliedPaymentAccountCode, row.PayableAccountCode);
    }

    public async Task<int> ReadCurrentVersionAsync(long companyId, CancellationToken cancellationToken) =>
        (await FindAsync(companyId, cancellationToken))?.Version ?? 0;

    private Task<PurchasePaymentAccountMapping?> FindAsync(long companyId, CancellationToken cancellationToken) =>
        companyId <= 0 || db.CurrentCompanyId != companyId
            ? Task.FromResult<PurchasePaymentAccountMapping?>(null)
            : db.Set<PurchasePaymentAccountMapping>().AsNoTracking()
                .Where(x => x.CompanyId == companyId)
                .SingleOrDefaultAsync(cancellationToken);
}

/// <summary>
/// WU-FI-006a4a（ADR-251）：GL 的 <c>FI/PaymentWriteOff</c> 映射版本來源。核銷傳票（借應付／貸暫付）與付款共用
/// 同一映射列，因此版本就是同一列的列版本；委派 <see cref="PurchasePaymentAccountMapStore"/>，公司範圍與封閉失敗規則相同。
/// </summary>
public sealed class PaymentWriteOffMappingVersionSource(MyErpDbContext db) : IGlPostingMappingVersionSource
{
    private readonly PurchasePaymentAccountMapStore store = new(db);

    public string SourceModule => PurchasePaymentAccountMapStore.PaymentSourceModule;

    public string SourceType => PurchasePaymentSettlement.SettlementType;

    public Task<int> ReadCurrentVersionAsync(long companyId, CancellationToken cancellationToken) =>
        store.ReadCurrentVersionAsync(companyId, cancellationToken);
}
