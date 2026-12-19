using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;

namespace MyERP.Modules.Finance.Application;

/// <summary>Client fields for a single permanent, company-scoped fund-account opening claim.</summary>
public sealed record FiCashOpeningInput(long FundAccountId, DateOnly EffectiveDate,
    [property: System.Text.Json.Serialization.JsonNumberHandling(System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString)]
    decimal Amount);

public sealed record FiCashOpeningUpdate(int Version, DateOnly EffectiveDate,
    [property: System.Text.Json.Serialization.JsonNumberHandling(System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString)]
    decimal Amount);

public sealed record FiCashOpeningDetail(long Id, long FundAccountId, string? FundAccountCode,
    string? FundAccountName, DateOnly EffectiveDate, string BaseCurrency, decimal Amount,
    FiCashOpeningStatus Status, int Version, long? ApprovalInstanceId, int? ApprovalInstanceVersion,
    long? GlJournalId, DateTime CreatedAt, DateTime? UpdatedAt);

public static class FiCashOpeningErrors
{
    public const string NotFound = "FI.CASH_OPENING.NOT_FOUND";
    public const string AlreadyExists = "FI.CASH_OPENING.ALREADY_EXISTS";
    public const string InvalidStatus = "FI.CASH_OPENING.INVALID_STATUS";
    public const string AccountInactive = "FI.CASH_OPENING.ACCOUNT_INACTIVE";
    public const string AccountCurrencyMismatch = "FI.CASH_OPENING.ACCOUNT_CURRENCY_MISMATCH";
    public const string AccountUnmapped = "FI.CASH_OPENING.ACCOUNT_UNMAPPED";
    public const string BaseCurrencyMissing = "FI.CASH_OPENING.BASE_CURRENCY_MISSING";
    public const string HistoryExists = "FI.CASH_OPENING.HISTORY_EXISTS";
}

/// <summary>
/// WU-FI-010a3b1b draft slice. A saved claim does not certify a cash balance. A permanent
/// company/account key and a historical cash-line check prevent an opening from being used to
/// silently backfill an account that already has posted transactions.
/// </summary>
public sealed class FiCashOpeningDraftService(MyErpDbContext db, ICurrentCompany currentCompany,
    ICurrentAuthorization authorization, IFundAccountLookup funds, ICurrencyLookup currencies)
{
    public const string ViewPermission = "CM.CASH_OPENING.VIEW";
    public const string CreatePermission = "CM.CASH_OPENING.CREATE";
    public const string EditPermission = "CM.CASH_OPENING.EDIT";

    public async Task<FiCashOpeningDetail> GetAsync(long fundAccountId, CancellationToken token = default)
    {
        var companyId = await FinanceAccess.RequireAsync(currentCompany, authorization, ViewPermission, token);
        var account = await funds.FindByIdAsync(fundAccountId, token)
            ?? throw Missing(fundAccountId);
        var row = await db.Set<FiCashOpening>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.CompanyId == companyId && x.FundAccountId == fundAccountId, token)
            ?? throw Missing(fundAccountId);
        return Detail(row, account);
    }

    public async Task<FiCashOpeningDetail> CreateAsync(FiCashOpeningInput input,
        CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var companyId = await FinanceAccess.RequireAsync(currentCompany, authorization, CreatePermission, token);
        Validate(input.FundAccountId, input.EffectiveDate, input.Amount);
        var (account, currency) = await PrepareAsync(input.FundAccountId, token);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        try
        {
            if (await db.Set<FiCashOpening>().AnyAsync(x => x.CompanyId == companyId
                && x.FundAccountId == input.FundAccountId, token))
                throw new ConflictException(FiCashOpeningErrors.AlreadyExists,
                    "An opening claim already exists for this fund account.");
            await RequireNoHistoryAsync(companyId, input.FundAccountId, token);
            var row = new FiCashOpening
            {
                CompanyId = companyId, FundAccountId = input.FundAccountId,
                EffectiveDate = input.EffectiveDate, BaseCurrency = currency, Amount = input.Amount
            };
            db.Add(row);
            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
            return Detail(row, account);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            throw new ConflictException(FiCashOpeningErrors.AlreadyExists,
                "An opening claim already exists for this fund account.");
        }
    }

    public async Task<FiCashOpeningDetail> UpdateAsync(long fundAccountId, FiCashOpeningUpdate input,
        CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        var companyId = await FinanceAccess.RequireAsync(currentCompany, authorization, EditPermission, token);
        Validate(fundAccountId, input.EffectiveDate, input.Amount);
        var (account, currency) = await PrepareAsync(fundAccountId, token);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
        await db.Database.SqlQueryRaw<long>(
            "SELECT [id] AS [Value] FROM dbo.fi_cash_opening WITH (UPDLOCK, HOLDLOCK) " +
            "WHERE [company_id] = {0} AND [fund_account_id] = {1}", companyId, fundAccountId)
            .ToListAsync(token);
        var row = await db.Set<FiCashOpening>().SingleOrDefaultAsync(x => x.CompanyId == companyId
            && x.FundAccountId == fundAccountId, token) ?? throw Missing(fundAccountId);
        if (input.Version < 1 || row.Version != input.Version) throw new ConflictException();
        if (row.Status is not (FiCashOpeningStatus.Draft or FiCashOpeningStatus.Rejected))
            throw new BusinessRuleException(FiCashOpeningErrors.InvalidStatus,
                "Only a Draft or Rejected opening may be edited.");
        await RequireNoHistoryAsync(companyId, fundAccountId, token);
        row.EffectiveDate = input.EffectiveDate;
        row.Amount = input.Amount;
        row.BaseCurrency = currency;
        row.Status = FiCashOpeningStatus.Draft;
        row.ApprovalInstanceId = null;
        row.ApprovalInstanceVersion = null;
        try { await db.SaveChangesAsync(token); }
        catch (DbUpdateConcurrencyException) { throw new ConflictException(); }
        await transaction.CommitAsync(token);
        return Detail(row, account);
    }

    private async Task<(FundAccountInfo Account, string Currency)> PrepareAsync(long fundAccountId,
        CancellationToken token)
    {
        var account = await funds.FindByIdAsync(fundAccountId, token) ?? throw Missing(fundAccountId);
        if (!account.IsActive)
            throw new BusinessRuleException(FiCashOpeningErrors.AccountInactive, "The fund account is inactive.");
        if (string.IsNullOrWhiteSpace(account.LedgerAccountCode))
            throw new BusinessRuleException(FiCashOpeningErrors.AccountUnmapped,
                "The fund account has no mapped ledger account.");
        var currency = (await currencies.GetBaseCurrencyAsync(token))?.Code
            ?? throw new BusinessRuleException(FiCashOpeningErrors.BaseCurrencyMissing,
                "The company base currency is not configured.");
        if (!string.Equals(account.CurrencyCode, currency, StringComparison.Ordinal))
            throw new BusinessRuleException(FiCashOpeningErrors.AccountCurrencyMismatch,
                "The fund account must use the company base currency.");
        return (account, currency);
    }

    private async Task RequireNoHistoryAsync(long companyId, long fundAccountId, CancellationToken token)
    {
        if (await db.Set<FiCashBookLine>().AsNoTracking().AnyAsync(x => x.CompanyId == companyId
            && x.FundAccountId == fundAccountId, token))
            throw new BusinessRuleException(FiCashOpeningErrors.HistoryExists,
                "The fund account already has posted cash book lines; an opening cannot backfill its history.");
    }

    private static void Validate(long fundAccountId, DateOnly date, decimal amount)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (fundAccountId <= 0) errors["fundAccountId"] = ["Choose a fund account."];
        if (date == default) errors["effectiveDate"] = ["Choose an effective date."];
        if (amount is < -999_999_999_999_999.9999m or > 999_999_999_999_999.9999m
            || decimal.Round(amount, 4) != amount)
            errors["amount"] = ["Amount must have at most four decimals and fit decimal(19,4)."];
        if (errors.Count > 0) throw new RequestValidationException(errors);
    }

    private static FiCashOpeningDetail Detail(FiCashOpening row, FundAccountInfo account) =>
        new(row.Id, row.FundAccountId, account.Code, account.Name, row.EffectiveDate,
            row.BaseCurrency, row.Amount, row.Status, row.Version, row.ApprovalInstanceId,
            row.ApprovalInstanceVersion, row.GlJournalId, row.CreatedAt, row.UpdatedAt);

    private static NotFoundException Missing(long id) =>
        new(FiCashOpeningErrors.NotFound, "Cash opening fund account", id);
}
