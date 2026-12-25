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

/// <summary>Authorised FI owner of a saved customer statement movement set.</summary>
public sealed class FiCustomerStatementOwner(MyErpDbContext db, ICurrentCompany company,
    ICurrentAuthorization authorization, ICustomerLabels customers, ICurrencyLookup currencies,
    IClock clock) : IFinanceCustomerStatementSource
{
    public const string ViewPermission = "AR.STATEMENT.VIEW";
    private const string DigestDomain = "MyERP.FI.CustomerStatementActor.v1";
    private readonly FiStatementManifestStore manifests = new(db);

    /// <summary>Test seam for saved-capture lookup; dependency injection uses the public constructor.</summary>
    internal FiCustomerStatementOwner(MyErpDbContext db, ICurrentCompany company,
        ICurrentAuthorization authorization, ICustomerLabels customers, ICurrencyLookup currencies,
        IClock clock, IFiStatementManifestReader reader)
        : this(db, company, authorization, customers, currencies, clock) =>
        manifests = new FiStatementManifestStore(db, reader);

    async Task<FinanceCustomerStatementPage> IFinanceCustomerStatementSource.CaptureAsync(
        long customerId, DateOnly from, DateOnly through, CancellationToken cancellationToken) =>
        ToContract(await CaptureAsync(customerId, from, through, cancellationToken));

    async Task<FinanceCustomerStatementPage> IFinanceCustomerStatementSource.ReadAsync(
        long manifestId, long customerId, DateOnly from, DateOnly through, int page, int pageSize,
        CancellationToken cancellationToken) =>
        ToContract(await ReadAsync(manifestId, customerId, from, through, page, pageSize, cancellationToken));

    private static FinanceCustomerStatementPage ToContract(FiStatementPage page) => new(
        page.ManifestId, page.From, page.Through, page.BaseCurrency, page.CapturedAt,
        page.ExpiresAt, page.Opening, page.Charges, page.Credits, page.Allocations,
        page.Closing, page.TotalLines, page.Page, page.PageSize,
        page.Lines.Select(x => new FinanceCustomerStatementLine(x.Movement.LineId,
            x.Movement.BusinessDate, x.Movement.PostingTime, x.Movement.PostingSequence,
            x.Movement.Kind.ToString(), x.Movement.SourceModule, x.Movement.SourceId,
            x.Movement.JournalId, x.SignedAmount, x.RunningBalance)).ToArray());

    public async Task<FiStatementPage> CaptureAsync(long customerId, DateOnly from,
        DateOnly through, CancellationToken token = default)
    {
        var actor = await RequireActorAsync(token);
        FiStatementOwnerSupport.Validate("customerId", "Customer", customerId, from, through);
        await RequireCustomerAsync(customerId, token);
        var currency = FiStatementOwnerSupport.RequireBaseCurrency(
            (await currencies.GetBaseCurrencyAsync(token))?.Code);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Snapshot, token);
        var rows = await new FiCustomerStatementSourceReader(db).ReadVerifiedAsync(
            actor.CompanyId, customerId, currency, through, token);
        var capturedAt = new DateTimeOffset(clock.LocalNow, clock.Offset);
        var record = FiStatementManifestCodec.Create(actor.CompanyId, customerId, currency,
            from, through, rows, actor.UserId, capturedAt, ActorDigest(actor),
            FiStatementPartnerKind.Customer);
        await manifests.SaveVerifiedAsync(record, token);
        await tx.CommitAsync(token);
        return FiStatementOwnerSupport.Page(record, FiStatementManifestCodec.Read(record), 1,
            FiStatementOwnerSupport.FirstPageSize);
    }

    public async Task<FiStatementPage> ReadAsync(long manifestId, long customerId,
        DateOnly from, DateOnly through, int page, int pageSize, CancellationToken token = default)
    {
        var actor = await RequireActorAsync(token);
        FiStatementOwnerSupport.Validate("customerId", "Customer", customerId, from, through);
        FiStatementOwnerSupport.ValidatePage(manifestId, page, pageSize);
        await RequireCustomerAsync(customerId, token);
        var (record, result) = await manifests.ReadSavedAsync(manifestId, actor.CompanyId,
            FiStatementPartnerKind.Customer, customerId, actor.UserId, ActorDigest(actor), clock.Now, token);
        if (record.FromDate != from || record.ThroughDate != through)
            throw new ConflictException("FI.STATEMENT.MANIFEST_INVALID", "Statement range changed.");
        return FiStatementOwnerSupport.Page(record, result, page, pageSize);
    }

    private Task<UserCompanyAuthorization> RequireActorAsync(CancellationToken token) =>
        FiStatementOwnerSupport.RequireActorAsync(company, authorization, ViewPermission,
            "Company customer statement permission is required.", token);

    private async Task RequireCustomerAsync(long customerId, CancellationToken token)
    {
        var labels = await customers.GetLabelsAsync([customerId], token);
        if (!labels.ContainsKey(customerId))
            throw new NotFoundException("FI.STATEMENT.CUSTOMER_NOT_FOUND", "Customer", customerId);
    }

    private static string ActorDigest(UserCompanyAuthorization actor) =>
        FiStatementOwnerSupport.ActorDigest(actor, ViewPermission, DigestDomain);
}
