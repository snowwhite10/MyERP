using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Numbering;
using MyERP.Shared.Security;
using MyERP.Shared.Time;

namespace MyERP.Modules.Finance.Application;

public sealed record PurchasePaymentDraftInput(long SupplierId, long BankAccountId, string? BankReference,
    DateOnly BusinessDate,
    [property: System.Text.Json.Serialization.JsonNumberHandling(System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString)]
    decimal Amount, string? Remark);

public sealed record PurchasePaymentDraftDetail(long Id, string DocumentNo, long SupplierId, string? SupplierCode,
    string? SupplierName, long BankAccountId, string? BankAccountCode, string? BankAccountName,
    string BankReference, DateOnly BusinessDate, string Currency, decimal Amount, string? Remark,
    PurchasePaymentDocumentStatus Status, int Version)
{
    /// <summary>Committed unapplied amount from the posting source; null until Posted (same source as the list).</summary>
    public decimal? UnappliedAmount { get; init; }

    /// <summary>Payment posting GL journal; null until Posted.</summary>
    public long? JournalId { get; init; }
}

public static class PurchasePaymentDraftErrors
{
    public const string NotFound = "FI.PURCHASE_PAYMENT.NOT_FOUND";
    public const string InvalidStatus = "FI.PURCHASE_PAYMENT.INVALID_STATUS";
    public const string BankReferenceDuplicate = "FI.PURCHASE_PAYMENT.BANK_REFERENCE_DUPLICATE";
    public const string BaseCurrencyMissing = "FI.PURCHASE_PAYMENT.BASE_CURRENCY_MISSING";
    public const string FundAccountNotFound = "FI.PURCHASE_PAYMENT.FUND_ACCOUNT_NOT_FOUND";
    public const string FundAccountInactive = "FI.PURCHASE_PAYMENT.FUND_ACCOUNT_INACTIVE";
    public const string FundAccountCurrencyMismatch = "FI.PURCHASE_PAYMENT.FUND_ACCOUNT_CURRENCY_MISMATCH";
}

/// <summary>Company-scoped purchase payment Draft writes. Posting and allocation belong to later work units.</summary>
public sealed class PurchasePaymentDraftService(MyErpDbContext db, ICurrentCompany currentCompany,
    ICurrentAuthorization authorization, INumberGenerator numbers, ICurrencyLookup currencies,
    ISupplierLookup suppliers, ISupplierSelectionOptions supplierOptions, IFundAccountLookup funds, IClock clock)
{
    public const string DocumentType = "AP.PAYMENT";
    public const string ViewPermission = "AP.PAYMENT.VIEW";
    public const string CreatePermission = "AP.PAYMENT.CREATE";
    public const string EditPermission = "AP.PAYMENT.EDIT";
    public const string DeletePermission = "AP.PAYMENT.DELETE";
    /// <summary>Submit/withdraw (<see cref="PurchasePaymentSubmissionService"/>, WU-FI-006b1).</summary>
    public const string SubmitPermission = "AP.PAYMENT.SUBMIT";

    public async Task<PurchasePaymentDraftDetail> CreateAsync(PurchasePaymentDraftInput input,
        CancellationToken token = default)
    {
        var companyId = await FinanceAccess.RequireAsync(currentCompany, authorization, CreatePermission, token);
        var clean = Validate(input);
        var currency = await PrepareAsync(clean, token);
        long id;
        await using (var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token))
        {
            try
            {
                await EnsureReferenceFreeAsync(companyId, clean, null, token);
                var row = new PurchasePaymentDocument
                {
                    CompanyId = companyId,
                    DocumentNo = await numbers.NextAsync(DocumentType, clean.BusinessDate, token),
                    SupplierId = clean.SupplierId,
                    BankAccountId = clean.BankAccountId,
                    BankReference = clean.BankReference!,
                    BusinessDate = clean.BusinessDate,
                    Currency = currency,
                    Amount = clean.Amount,
                    Remark = clean.Remark,
                };
                db.Add(row);
                await db.SaveChangesAsync(token);
                await transaction.CommitAsync(token);
                id = row.Id;
            }
            catch (Exception ex)
            {
                await RollbackAsync(transaction);
                throw Translate(ex);
            }
        }
        return await ReadAsync(id, token);
    }

    public async Task<PurchasePaymentDraftDetail> ReplaceAsync(long id, int version, PurchasePaymentDraftInput input,
        CancellationToken token = default)
    {
        var companyId = await FinanceAccess.RequireAsync(currentCompany, authorization, EditPermission, token);
        var clean = Validate(input);
        await using (var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token))
        {
            try
            {
                var row = await LoadEditableAsync(companyId, id, version, token);
                var currency = await PrepareAsync(clean, token);
                await EnsureReferenceFreeAsync(companyId, clean, id, token);
                row.SupplierId = clean.SupplierId;
                row.BankAccountId = clean.BankAccountId;
                row.BankReference = clean.BankReference!;
                row.BusinessDate = clean.BusinessDate;
                row.Currency = currency;
                row.Amount = clean.Amount;
                row.Remark = clean.Remark;
                row.Status = PurchasePaymentDocumentStatus.Draft;
                db.Entry(row).Property(x => x.Remark).IsModified = true;
                await db.SaveChangesAsync(token);
                await transaction.CommitAsync(token);
            }
            catch (Exception ex)
            {
                await RollbackAsync(transaction);
                throw Translate(ex);
            }
        }
        return await ReadAsync(id, token);
    }

    public async Task DeleteAsync(long id, int version, CancellationToken token = default)
    {
        var companyId = await FinanceAccess.RequireAsync(currentCompany, authorization, DeletePermission, token);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
        try
        {
            var row = await LoadEditableAsync(companyId, id, version, token);
            row.IsDeleted = true;
            row.DeletedAt = clock.LocalNow;
            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
        }
        catch (Exception ex)
        {
            await RollbackAsync(transaction);
            throw Translate(ex);
        }
    }

    public async Task<PurchasePaymentDraftDetail> GetAsync(long id, CancellationToken token = default)
    {
        await FinanceAccess.RequireAsync(currentCompany, authorization, ViewPermission, token);
        return await ReadAsync(id, token);
    }

    public static PurchasePaymentDraftInput Validate(PurchasePaymentDraftInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        void Fail(string field, string reason) => errors.TryAdd(field, [reason]);
        var reference = input.BankReference?.Trim();
        var remark = string.IsNullOrWhiteSpace(input.Remark) ? null : input.Remark.Trim();
        if (input.SupplierId <= 0) Fail("supplierId", "Supplier is required.");
        if (input.BankAccountId <= 0) Fail("bankAccountId", "Fund account is required.");
        if (!CollectionReceiptPostingRules.IsCanonicalBankReference(reference))
            Fail("bankReference", "Withdrawal reference is required, at most 50 characters, without control characters.");
        if (input.BusinessDate == default) Fail("businessDate", "Business date is required.");
        if (input.Amount <= 0m || input.Amount > CollectionReceiptDocumentService.MaxAmount
            || decimal.Round(input.Amount, 4) != input.Amount)
            Fail("amount", "Amount must be positive, at most 999,999,999,999,999.9999, and have at most four decimals.");
        if (remark is { Length: > 500 }) Fail("remark", "Remark must be at most 500 characters.");
        if (errors.Count > 0) throw new RequestValidationException(errors);
        return input with { BankReference = reference, Remark = remark };
    }

    /// <summary>Base currency, Approved MD supplier and active base-currency fund account; returns the base currency.
    /// Also used to re-check a saved document on submit.</summary>
    internal async Task<string> PrepareAsync(PurchasePaymentDraftInput input, CancellationToken token)
    {
        var currency = (await currencies.GetBaseCurrencyAsync(token))?.Code
            ?? throw new BusinessRuleException(PurchasePaymentDraftErrors.BaseCurrencyMissing,
                "The company base currency is not set.");
        await suppliers.RequireApprovedAsync(input.SupplierId, token);
        var fund = await funds.FindByIdAsync(input.BankAccountId, token)
            ?? throw new BusinessRuleException(PurchasePaymentDraftErrors.FundAccountNotFound,
                "The fund account does not exist in the current company.");
        if (!fund.IsActive)
            throw new BusinessRuleException(PurchasePaymentDraftErrors.FundAccountInactive, "The fund account is inactive.");
        if (!string.Equals(fund.CurrencyCode, currency, StringComparison.Ordinal))
            throw new BusinessRuleException(PurchasePaymentDraftErrors.FundAccountCurrencyMismatch,
                "Purchase payments must use a fund account in the company base currency.");
        return currency;
    }

    private async Task<PurchasePaymentDocument> LoadEditableAsync(long companyId, long id, int version,
        CancellationToken token)
    {
        await db.Database.SqlQueryRaw<long>(
            "SELECT [id] AS [Value] FROM dbo.ap_purchase_payment_doc WITH (UPDLOCK, HOLDLOCK) " +
            "WHERE [id] = {0} AND [company_id] = {1} AND [is_deleted] = 0", id, companyId).ToListAsync(token);
        var row = await db.Set<PurchasePaymentDocument>().SingleOrDefaultAsync(x => x.Id == id, token)
            ?? throw new NotFoundException(PurchasePaymentDraftErrors.NotFound, "Purchase payment", id);
        if (version < 1 || row.Version != version) throw new ConflictException();
        if (row.Status is not (PurchasePaymentDocumentStatus.Draft or PurchasePaymentDocumentStatus.Rejected))
            throw new BusinessRuleException(PurchasePaymentDraftErrors.InvalidStatus,
                "Only a Draft or Rejected purchase payment can be changed or deleted.");
        return row;
    }

    private async Task EnsureReferenceFreeAsync(long companyId, PurchasePaymentDraftInput input, long? selfId,
        CancellationToken token)
    {
        var used = await db.Set<PurchasePaymentDocument>().AsNoTracking().AnyAsync(x =>
                x.CompanyId == companyId && x.BankAccountId == input.BankAccountId
                && x.BankReference == input.BankReference && (selfId == null || x.Id != selfId), token)
            || await db.Set<PurchasePaymentSource>().AsNoTracking().AnyAsync(x =>
                x.CompanyId == companyId && x.BankAccountId == input.BankAccountId
                && x.BankReference == input.BankReference, token);
        if (used) throw ReferenceConflict();
    }

    private static ConflictException ReferenceConflict() => new(PurchasePaymentDraftErrors.BankReferenceDuplicate,
        "This withdrawal reference is already used for the fund account.");

    private static Exception Translate(Exception ex) => ex switch
    {
        DbUpdateConcurrencyException => new ConflictException(),
        DbUpdateException { InnerException: SqlException { Number: 2601 or 2627 } sql }
            when sql.Message.Contains("bank_reference", StringComparison.OrdinalIgnoreCase) => ReferenceConflict(),
        _ => ex,
    };

    private async Task RollbackAsync(IDbContextTransaction transaction)
    {
        try { await transaction.RollbackAsync(CancellationToken.None); }
        catch (InvalidOperationException) { /* SQL may already have aborted the transaction. */ }
        db.ChangeTracker.Clear();
    }

    private async Task<PurchasePaymentDraftDetail> ReadAsync(long id, CancellationToken token)
    {
        var row = await db.Set<PurchasePaymentDocument>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, token)
            ?? throw new NotFoundException(PurchasePaymentDraftErrors.NotFound, "Purchase payment", id);
        var supplier = (await supplierOptions.SavedAsync([row.SupplierId], token)).SingleOrDefault();
        var fund = await funds.FindByIdAsync(row.BankAccountId, token);
        var source = row.Status == PurchasePaymentDocumentStatus.Posted
            ? await db.Set<PurchasePaymentSource>().AsNoTracking()
                .Where(p => p.SourceType == PurchasePaymentSource.PaymentType && p.SourceId == row.Id)
                .Select(p => new { p.UnappliedAmount, p.GlJournalId }).FirstOrDefaultAsync(token)
            : null;
        return new(row.Id, row.DocumentNo, row.SupplierId, supplier?.Code, supplier?.Name,
            row.BankAccountId, fund?.Code, fund?.Name, row.BankReference, row.BusinessDate, row.Currency,
            row.Amount, row.Remark, row.Status, row.Version)
        {
            UnappliedAmount = source?.UnappliedAmount,
            JournalId = source?.GlJournalId,
        };
    }
}
