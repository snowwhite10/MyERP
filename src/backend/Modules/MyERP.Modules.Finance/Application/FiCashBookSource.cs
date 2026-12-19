using System.Data;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Contracts;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;

namespace MyERP.Modules.Finance.Application;

/// <summary>One committed cash-side movement with its saved GL source identity and running book balance.</summary>
public sealed record FiCashBookEntry(long JournalLineId, long JournalId, DateOnly BusinessDate, DateTime PostedAt,
    string SourceModule, string SourceType, long SourceId, string AccountCode, decimal Debit, decimal Credit,
    decimal RunningBalance);

/// <summary>
/// Complete book of one fund account over an inclusive range. <see cref="Opening"/> is certified by the Posted
/// <c>fi_cash_opening</c> of <see cref="OpeningEffectiveDate"/> plus every verified movement before <see cref="From"/>.
/// </summary>
public sealed record FiCashBookSnapshot(long CompanyId, long FundAccountId, string FundAccountCode,
    string FundAccountName, bool FundAccountActive, string BaseCurrency, DateOnly From, DateOnly Through,
    DateOnly OpeningEffectiveDate, decimal Opening, decimal Debits, decimal Credits, decimal Closing,
    IReadOnlyList<FiCashBookEntry> Lines);

public static class FiCashBookErrors
{
    /// <summary>404: the fund account does not exist in the current company (MD public contract).</summary>
    public const string FundAccountNotFound = "FI.CASH_BOOK.FUND_ACCOUNT_NOT_FOUND";
    /// <summary>422: no Posted opening certifies this account, so no balance can be asserted.</summary>
    public const string OpeningMissing = "FI.CASH_BOOK.OPENING_MISSING";
    /// <summary>422: the requested start precedes the certified opening date.</summary>
    public const string BeforeOpening = "FI.CASH_BOOK.BEFORE_OPENING";
    /// <summary>422: the fund account or saved opening is not in the company base currency.</summary>
    public const string UnsupportedCurrency = "FI.CASH_BOOK.UNSUPPORTED_CURRENCY";
    public const string BaseCurrencyMissing = "FI.CASH_BOOK.BASE_CURRENCY_MISSING";
    /// <summary>422: saved opening, cash lines and GL evidence do not agree.</summary>
    public const string SourceIncomplete = "FI.CASH_BOOK.SOURCE_INCOMPLETE";
    public const string Overflow = "FI.CASH_BOOK.OVERFLOW";
    public const string TooManyRows = "FI.CASH_BOOK.TOO_MANY_ROWS";
}

/// <summary>
/// WU-FI-010a3b2a (ADR-284): FI-owned, company-authorised read of one fund account's committed cash book in one SQL
/// Snapshot transaction. The fund account is resolved only through MD's public contract. Balances are asserted only
/// when a Posted opening exists, its GL source and cash leg agree with the opening row, no movement predates it, and
/// every saved cash leg matches its Posted GL line; otherwise a named 422 is raised and no number is returned.
/// Paging, a durable manifest and HTTP belong to WU-FI-010a3b2b.
/// </summary>
public sealed class FiCashBookSource(MyErpDbContext db, ICurrentCompany company,
    ICurrentAuthorization authorization, IFundAccountLookup funds, ICurrencyLookup currencies)
{
    public const string ViewPermission = "CM.CASH_BOOK.VIEW";
    public const int MaxRangeDays = 366;
    /// <summary>Upper bound of verified movements up to <c>through</c> (opening history included) per read.</summary>
    public const int MaxMovements = 100_000;

    public async Task<FiCashBookSnapshot> ReadAsync(long fundAccountId, DateOnly from, DateOnly through,
        CancellationToken cancellationToken = default)
    {
        var actor = await authorization.GetAsync(cancellationToken);
        if (company.CompanyId is not > 0 || actor is null || actor.CompanyId != company.CompanyId
            || actor.UserId <= 0 || actor.RoleIds.Count == 0
            || actor.FilterFor(ViewPermission)?.EffectiveScope != DataScope.Company)
            throw new ForbiddenException("COMMON.PERMISSION.DENIED", "Company cash book permission is required.");

        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (fundAccountId <= 0) errors["fundAccountId"] = ["Choose a fund account."];
        if (from == default || through == default || from > through
            || through.DayNumber - from.DayNumber + 1 > MaxRangeDays)
            errors["dateRange"] = [$"Choose a date range of 1 to {MaxRangeDays} days."];
        if (errors.Count > 0) throw new RequestValidationException(errors);

        var companyId = actor.CompanyId;
        var account = await funds.FindByIdAsync(fundAccountId, cancellationToken)
            ?? throw new NotFoundException(FiCashBookErrors.FundAccountNotFound, "Fund account", fundAccountId);
        var currency = await currencies.GetBaseCurrencyAsync(cancellationToken)
            ?? throw new BusinessRuleException(FiCashBookErrors.BaseCurrencyMissing, "Company base currency is missing.");
        if (!string.Equals(account.CurrencyCode, currency.Code, StringComparison.Ordinal))
            throw new BusinessRuleException(FiCashBookErrors.UnsupportedCurrency,
                "Only fund accounts in the company base currency have a cash book.");

        FiCashOpening? opening;
        List<FiCashBookLine> lines;
        Dictionary<long, GlJournalLine> glLines;
        Dictionary<long, GlJournal> journals;
        Dictionary<long, GlSourceKey> keys;
        await using (var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Snapshot, cancellationToken))
        {
            opening = await db.Set<FiCashOpening>().AsNoTracking()
                .SingleOrDefaultAsync(x => x.CompanyId == companyId && x.FundAccountId == fundAccountId,
                    cancellationToken);
            if (opening is null || opening.Status != FiCashOpeningStatus.Posted)
                throw new BusinessRuleException(FiCashBookErrors.OpeningMissing,
                    "This fund account has no approved opening, so its balance is unknown.");
            if (from < opening.EffectiveDate)
                throw new BusinessRuleException(FiCashBookErrors.BeforeOpening,
                    $"The cash book starts on the approved opening date {opening.EffectiveDate:yyyy-MM-dd}.");

            var count = await db.Set<FiCashBookLine>().AsNoTracking()
                .CountAsync(x => x.CompanyId == companyId && x.FundAccountId == fundAccountId
                    && x.BusinessDate <= through, cancellationToken);
            if (count > MaxMovements)
                throw new BusinessRuleException(FiCashBookErrors.TooManyRows,
                    "This fund account has too many movements for one read. Contact support.");
            lines = await db.Set<FiCashBookLine>().AsNoTracking()
                .Where(x => x.CompanyId == companyId && x.FundAccountId == fundAccountId && x.BusinessDate <= through)
                .OrderBy(x => x.BusinessDate).ThenBy(x => x.PostedAt).ThenBy(x => x.JournalId)
                .ThenBy(x => x.JournalLineId)
                .ToListAsync(cancellationToken);
            var lineIds = lines.Select(x => x.JournalLineId).ToArray();
            var journalIds = lines.Select(x => x.JournalId).Distinct().ToArray();
            var keyIds = lines.Select(x => x.SourceKeyId).Append(opening.GlSourceKeyId ?? 0).Distinct().ToArray();
            glLines = await db.Set<GlJournalLine>().AsNoTracking()
                .Where(x => x.CompanyId == companyId && lineIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, cancellationToken);
            journals = await db.Set<GlJournal>().AsNoTracking()
                .Where(x => x.CompanyId == companyId && journalIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, cancellationToken);
            keys = await db.Set<GlSourceKey>().AsNoTracking()
                .Where(x => x.CompanyId == companyId && keyIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }

        if (opening.BaseCurrency != currency.Code)
            throw new BusinessRuleException(FiCashBookErrors.UnsupportedCurrency,
                "The approved opening was recorded in another base currency.");
        VerifyOpening(opening, lines, keys);
        var movements = new List<FiCashBookMovement>(lines.Count);
        foreach (var line in lines)
        {
            if (!glLines.TryGetValue(line.JournalLineId, out var gl) || !journals.TryGetValue(line.JournalId, out var journal)
                || !keys.TryGetValue(line.SourceKeyId, out var key) || !Agrees(line, gl, journal, key))
                throw Incomplete($"Cash line {line.Id} does not match its Posted GL journal line.");
            movements.Add(new FiCashBookMovement(line.JournalLineId, line.CompanyId, line.FundAccountId,
                line.BaseCurrency, line.BusinessDate, line.PostedAt, line.JournalId, line.SourceKeyId,
                line.GlAccountId, line.Debit, line.Credit));
        }

        var result = FiCashBookRules.Calculate(companyId, fundAccountId, currency.Code, from, through,
            openingVerified: true, movements);
        return result.Status switch
        {
            FiCashBookStatus.Ready => new FiCashBookSnapshot(companyId, fundAccountId, account.Code, account.Name,
                account.IsActive, currency.Code, from, through, opening.EffectiveDate, result.Opening!.Value,
                result.Debits!.Value, result.Credits!.Value, result.Closing!.Value,
                result.Lines.Select(x =>
                {
                    var key = keys[x.Movement.SourceKeyId];
                    return new FiCashBookEntry(x.Movement.JournalLineId, x.Movement.JournalId,
                        x.Movement.BusinessDate, x.Movement.PostedAt, key.SourceModule, key.SourceType, key.SourceId,
                        glLines[x.Movement.JournalLineId].AccountCode, x.Movement.Debit, x.Movement.Credit,
                        x.RunningBalance);
                }).ToArray()),
            FiCashBookStatus.Overflow => throw new BusinessRuleException(FiCashBookErrors.Overflow,
                "The cash book total exceeds the supported amount range."),
            FiCashBookStatus.InvalidRequest => throw new RequestValidationException("dateRange",
                "Choose a valid date range."),
            _ => throw Incomplete("Saved cash lines failed the cash book checks.")
        };
    }

    /// <summary>
    /// ADR-282/283: nonzero opening has exactly one cash leg on its effective date from its own GL source with the
    /// signed amount; zero opening has no GL identity. No cash leg may predate the opening.
    /// </summary>
    private static void VerifyOpening(FiCashOpening opening, List<FiCashBookLine> lines,
        Dictionary<long, GlSourceKey> keys)
    {
        if (lines.Any(x => x.BusinessDate < opening.EffectiveDate))
            throw Incomplete($"Cash lines predate the approved opening {opening.Id}.");
        if (opening.Amount == 0m)
        {
            if (opening.GlSourceKeyId is not null || opening.GlJournalId is not null)
                throw Incomplete($"Zero opening {opening.Id} carries a GL identity.");
            return;
        }
        if (opening.GlSourceKeyId is not long keyId || opening.GlJournalId is not long journalId
            || !keys.TryGetValue(keyId, out var key) || key.SourceModule != FinanceModuleContracts.ModuleCode
            || key.SourceType != Infrastructure.FiCashOpeningPostingService.SourceType || key.SourceId != opening.Id)
            throw Incomplete($"Opening {opening.Id} has no matching GL source.");
        var legs = lines.Where(x => x.SourceKeyId == keyId).ToArray();
        if (legs.Length != 1 || legs[0].JournalId != journalId || legs[0].BusinessDate != opening.EffectiveDate
            || legs[0].Debit - legs[0].Credit != opening.Amount)
            throw Incomplete($"Opening {opening.Id} does not match its saved cash leg.");
    }

    private static bool Agrees(FiCashBookLine line, GlJournalLine gl, GlJournal journal, GlSourceKey key) =>
        gl.JournalId == line.JournalId && gl.AccountId == line.GlAccountId
        && gl.Debit == line.Debit && gl.Credit == line.Credit
        && journal.Status == GlJournalStatus.Posted && journal.SourceKeyId == line.SourceKeyId
        && journal.BusinessDate == line.BusinessDate && journal.BaseCurrency == line.BaseCurrency
        && key.Id == line.SourceKeyId;

    private static BusinessRuleException Incomplete(string detail) =>
        new(FiCashBookErrors.SourceIncomplete, "Committed cash book evidence is incomplete: " + detail);
}
