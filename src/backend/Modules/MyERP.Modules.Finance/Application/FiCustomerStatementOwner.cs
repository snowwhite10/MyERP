using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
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
public sealed record FiCustomerStatementPage(long ManifestId, DateOnly From, DateOnly Through,
    string BaseCurrency, DateTimeOffset CapturedAt, DateTimeOffset ExpiresAt,
    decimal Opening, decimal Charges, decimal Credits, decimal Allocations, decimal Closing,
    int TotalLines, int Page, int PageSize, IReadOnlyList<FiStatementLine> Lines);

public sealed class FiCustomerStatementOwner(MyErpDbContext db, ICurrentCompany company,
    ICurrentAuthorization authorization, ICustomerLabels customers, ICurrencyLookup currencies,
    IClock clock) : IFinanceCustomerStatementSource
{
    public const string ViewPermission = "AR.STATEMENT.VIEW";

    async Task<FinanceCustomerStatementPage> IFinanceCustomerStatementSource.CaptureAsync(
        long customerId, DateOnly from, DateOnly through, CancellationToken cancellationToken) =>
        ToContract(await CaptureAsync(customerId, from, through, cancellationToken));

    async Task<FinanceCustomerStatementPage> IFinanceCustomerStatementSource.ReadAsync(
        long manifestId, long customerId, DateOnly from, DateOnly through, int page, int pageSize,
        CancellationToken cancellationToken) =>
        ToContract(await ReadAsync(manifestId, customerId, from, through, page, pageSize, cancellationToken));

    private static FinanceCustomerStatementPage ToContract(FiCustomerStatementPage page) => new(
        page.ManifestId, page.From, page.Through, page.BaseCurrency, page.CapturedAt,
        page.ExpiresAt, page.Opening, page.Charges, page.Credits, page.Allocations,
        page.Closing, page.TotalLines, page.Page, page.PageSize,
        page.Lines.Select(x => new FinanceCustomerStatementLine(x.Movement.LineId,
            x.Movement.BusinessDate, x.Movement.PostingTime, x.Movement.PostingSequence,
            x.Movement.Kind.ToString(), x.Movement.SourceModule, x.Movement.SourceId,
            x.Movement.JournalId, x.SignedAmount, x.RunningBalance)).ToArray());

    public async Task<FiCustomerStatementPage> CaptureAsync(long customerId, DateOnly from,
        DateOnly through, CancellationToken token = default)
    {
        var actor = await RequireActorAsync(token);
        Validate(customerId, from, through);
        await RequireCustomerAsync(customerId, token);
        var currency = (await currencies.GetBaseCurrencyAsync(token))?.Code;
        if (currency is null || currency.Length != 3 || currency.Any(c => c is < 'A' or > 'Z'))
            throw new ConflictException("FI.STATEMENT.BASE_CURRENCY_INVALID", "Company base currency is unavailable.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Snapshot, token);
        var rows = await new FiCustomerStatementSourceReader(db).ReadVerifiedAsync(
            actor.CompanyId, customerId, currency, through, token);
        var capturedAt = new DateTimeOffset(clock.LocalNow, clock.Offset);
        var record = FiStatementManifestCodec.Create(actor.CompanyId, customerId, currency,
            from, through, rows, actor.UserId, capturedAt, ActorDigest(actor));
        await new FiStatementManifestStore(db).SaveVerifiedAsync(record, token);
        await tx.CommitAsync(token);
        return Page(record, FiStatementManifestCodec.Read(record), 1, 50);
    }

    public async Task<FiCustomerStatementPage> ReadAsync(long manifestId, long customerId,
        DateOnly from, DateOnly through, int page, int pageSize, CancellationToken token = default)
    {
        var actor = await RequireActorAsync(token);
        Validate(customerId, from, through);
        if (manifestId <= 0)
            throw new RequestValidationException("manifestId", "Statement manifest is required.");
        if (page < 1)
            throw new RequestValidationException("page", "Page must be positive.");
        if (pageSize is < 1 or > 200)
            throw new RequestValidationException("pageSize", "Page size must be between 1 and 200.");
        await RequireCustomerAsync(customerId, token);
        var store = new FiStatementManifestStore(db);
        var result = await store.ReadAsync(manifestId, actor.CompanyId, customerId,
            actor.UserId, ActorDigest(actor), clock.Now, token);
        var record = await db.Set<FiStatementManifestRecord>().AsNoTracking()
            .SingleAsync(x => x.Id == manifestId && x.CompanyId == actor.CompanyId && x.PartnerId == customerId, token);
        if (record.FromDate != from || record.ThroughDate != through)
            throw new ConflictException("FI.STATEMENT.MANIFEST_INVALID", "Statement range changed.");
        return Page(record, result, page, pageSize);
    }

    private async Task<UserCompanyAuthorization> RequireActorAsync(CancellationToken token)
    {
        var actor = await authorization.GetAsync(token);
        if (company.CompanyId is not > 0 || actor?.CompanyId != company.CompanyId
            || actor.UserId <= 0 || actor.FilterFor(ViewPermission) is null
            || actor.FilterFor(ViewPermission)!.EffectiveScope != DataScope.Company)
            throw new ForbiddenException("COMMON.PERMISSION.DENIED", "Company customer statement permission is required.");
        return actor;
    }

    private async Task RequireCustomerAsync(long customerId, CancellationToken token)
    {
        var labels = await customers.GetLabelsAsync([customerId], token);
        if (!labels.ContainsKey(customerId))
            throw new NotFoundException("FI.STATEMENT.CUSTOMER_NOT_FOUND", "Customer", customerId);
    }

    private static void Validate(long customerId, DateOnly from, DateOnly through)
    {
        if (customerId <= 0) throw new RequestValidationException("customerId", "Customer is required.");
        if (from == default)
            throw new RequestValidationException("from", "Statement start date is required.");
        if (through == default || through < from || through.DayNumber - from.DayNumber >= 366)
            throw new RequestValidationException("through", "Statement range must contain 1 to 366 days.");
    }

    private static FiCustomerStatementPage Page(FiStatementManifestRecord record,
        FiStatementResult result, int page, int pageSize)
    {
        if (result.Status != FiStatementStatus.Ready || result.Opening is null
            || result.Charges is null || result.Credits is null || result.Allocations is null
            || result.Closing is null)
            throw new BusinessRuleException("FI.STATEMENT.SOURCE_INCOMPLETE", "Statement evidence is incomplete.");
        var offset = Math.Min(((long)page - 1) * pageSize, int.MaxValue);
        return new(record.Id, record.FromDate, record.ThroughDate, record.BaseCurrency,
            new DateTimeOffset(record.CreatedAt, record.ExpiresAt.Offset), record.ExpiresAt,
            result.Opening.Value, result.Charges.Value, result.Credits.Value,
            result.Allocations.Value, result.Closing.Value, result.Lines.Count, page, pageSize,
            result.Lines.Skip((int)offset).Take(pageSize).ToArray());
    }

    private static string ActorDigest(UserCompanyAuthorization actor)
    {
        var scope = actor.FilterFor(ViewPermission)!;
        var canonical = string.Join('|', "v1", actor.UserId.ToString(CultureInfo.InvariantCulture),
            actor.CompanyId.ToString(CultureInfo.InvariantCulture), actor.IsFullAccess ? "1" : "0",
            scope.EffectiveScope.ToString(), actor.BranchId?.ToString(CultureInfo.InvariantCulture) ?? "",
            actor.DepartmentId?.ToString(CultureInfo.InvariantCulture) ?? "",
            string.Join(',', actor.RoleIds.OrderBy(x => x)),
            string.Join(',', actor.Permissions.OrderBy(x => x.Key, StringComparer.Ordinal)
                .Select(x => x.Key + ":" + x.Value)));
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(
            "MyERP.FI.CustomerStatementActor.v1\n" + canonical)));
    }
}
