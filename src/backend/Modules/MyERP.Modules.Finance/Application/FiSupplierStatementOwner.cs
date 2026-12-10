using System.Data;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Contracts;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.Finance.Infrastructure;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;
using MyERP.Shared.Time;

namespace MyERP.Modules.Finance.Application;

/// <summary>Authorised FI owner of a saved supplier statement movement set (WU-FI-009a3, ADR-260).</summary>
public sealed class FiSupplierStatementOwner(MyErpDbContext db, ICurrentCompany company,
    ICurrentAuthorization authorization, ISupplierSelectionOptions suppliers, ICurrencyLookup currencies,
    IClock clock) : IFinanceSupplierStatementSource
{
    public const string ViewPermission = "AP.STATEMENT.VIEW";
    private const string DigestDomain = "MyERP.FI.SupplierStatementActor.v1";

    async Task<FinanceSupplierStatementPage> IFinanceSupplierStatementSource.CaptureAsync(
        long supplierId, DateOnly from, DateOnly through, CancellationToken cancellationToken) =>
        ToContract(await CaptureAsync(supplierId, from, through, cancellationToken));

    async Task<FinanceSupplierStatementPage> IFinanceSupplierStatementSource.ReadAsync(
        long manifestId, long supplierId, DateOnly from, DateOnly through, int page, int pageSize,
        CancellationToken cancellationToken) =>
        ToContract(await ReadAsync(manifestId, supplierId, from, through, page, pageSize, cancellationToken));

    private static FinanceSupplierStatementPage ToContract(FiStatementPage page) => new(
        page.ManifestId, page.From, page.Through, page.BaseCurrency, page.CapturedAt,
        page.ExpiresAt, page.Opening, page.Charges, page.Allocations, page.Closing,
        page.TotalLines, page.Page, page.PageSize,
        page.Lines.Select(x => new FinanceSupplierStatementLine(x.Movement.LineId,
            x.Movement.BusinessDate, x.Movement.PostingTime, x.Movement.PostingSequence,
            x.Movement.Kind.ToString(), x.Movement.SourceModule, x.Movement.SourceId,
            x.Movement.JournalId, x.SignedAmount, x.RunningBalance)).ToArray());

    public async Task<FiStatementPage> CaptureAsync(long supplierId, DateOnly from,
        DateOnly through, CancellationToken token = default)
    {
        var actor = await RequireActorAsync(token);
        FiStatementOwnerSupport.Validate("supplierId", "Supplier", supplierId, from, through);
        await RequireSupplierAsync(supplierId, token);
        var currency = FiStatementOwnerSupport.RequireBaseCurrency(
            (await currencies.GetBaseCurrencyAsync(token))?.Code);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Snapshot, token);
        var rows = await new FiSupplierStatementSourceReader(db).ReadVerifiedAsync(
            actor.CompanyId, supplierId, currency, through, token);
        var capturedAt = new DateTimeOffset(clock.LocalNow, clock.Offset);
        var record = FiStatementManifestCodec.Create(actor.CompanyId, supplierId, currency,
            from, through, rows, actor.UserId, capturedAt, ActorDigest(actor),
            FiStatementPartnerKind.Supplier);
        await new FiStatementManifestStore(db).SaveVerifiedAsync(record, token);
        await tx.CommitAsync(token);
        return FiStatementOwnerSupport.Page(record, FiStatementManifestCodec.Read(record), 1,
            FiStatementOwnerSupport.FirstPageSize);
    }

    public async Task<FiStatementPage> ReadAsync(long manifestId, long supplierId,
        DateOnly from, DateOnly through, int page, int pageSize, CancellationToken token = default)
    {
        var actor = await RequireActorAsync(token);
        FiStatementOwnerSupport.Validate("supplierId", "Supplier", supplierId, from, through);
        FiStatementOwnerSupport.ValidatePage(manifestId, page, pageSize);
        await RequireSupplierAsync(supplierId, token);
        var (record, result) = await new FiStatementManifestStore(db).ReadSavedAsync(manifestId,
            actor.CompanyId, FiStatementPartnerKind.Supplier, supplierId, actor.UserId,
            ActorDigest(actor), clock.Now, token);
        if (record.FromDate != from || record.ThroughDate != through)
            throw new ConflictException("FI.STATEMENT.MANIFEST_INVALID", "Statement range changed.");
        return FiStatementOwnerSupport.Page(record, result, page, pageSize);
    }

    private Task<UserCompanyAuthorization> RequireActorAsync(CancellationToken token) =>
        FiStatementOwnerSupport.RequireActorAsync(company, authorization, ViewPermission,
            "Company supplier statement permission is required.", token);

    /// <summary>Saved current-company suppliers stay visible when inactive; absent or foreign IDs are 404.</summary>
    private async Task RequireSupplierAsync(long supplierId, CancellationToken token)
    {
        var saved = await suppliers.SavedAsync([supplierId], token);
        if (!saved.Any(x => x.Id == supplierId))
            throw new NotFoundException("FI.STATEMENT.SUPPLIER_NOT_FOUND", "Supplier", supplierId);
    }

    private static string ActorDigest(UserCompanyAuthorization actor) =>
        FiStatementOwnerSupport.ActorDigest(actor, ViewPermission, DigestDomain);
}
