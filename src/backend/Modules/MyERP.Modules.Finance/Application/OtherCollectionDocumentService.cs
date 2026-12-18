using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Numbering;
using MyERP.Shared.Security;
using MyERP.Shared.Time;

namespace MyERP.Modules.Finance.Application;

/// <summary>
/// Client-editable other collection fields (REQ_F4116.2.2, BR-FI-051). Company, currency (MD base), number, status and
/// actor are server-derived; category and bank are MD IDs of the current company. There is no customer, invoice or
/// receivable target: the document is non-AR earned income (BR-FI-055).
/// </summary>
public sealed record OtherCollectionDocumentInput(string? PayerDescription, long IncomeCategoryId, long BankAccountId,
    string? BankReference, DateOnly BusinessDate,
    [property: System.Text.Json.Serialization.JsonNumberHandling(System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString)] decimal Amount,
    string? Remark);

/// <summary>
/// Saved other collection Draft. Category and fund account labels come from MD contracts and are null when MD no
/// longer has a current-company record (ADR-077). <see cref="JournalId"/> is set once a Posted source exists (WU-FI-007a4).
/// </summary>
public sealed record OtherCollectionDocumentDetail(long Id, string DocumentNo, string PayerDescription,
    long IncomeCategoryId, string? IncomeCategoryCode, string? IncomeCategoryName, long BankAccountId,
    string? BankAccountCode, string? BankAccountName, string BankReference, DateOnly BusinessDate, string Currency,
    decimal Amount, string? Remark, OtherCollectionDocumentStatus Status, int Version, DateTime CreatedAt,
    long CreatedBy, DateTime? UpdatedAt, long? UpdatedBy, long? JournalId);

public static class OtherCollectionDocumentErrors
{
    public const string NotFound = "FI.OTHER_COLLECTION.NOT_FOUND";
    /// <summary>422: only Draft or Rejected documents are edited or deleted (BR-FI-056).</summary>
    public const string InvalidStatus = "FI.OTHER_COLLECTION.INVALID_STATUS";
    /// <summary>409: a live Draft or a Posted source (including released Draft history) uses the reference (BR-FI-054).</summary>
    public const string BankReferenceDuplicate = "FI.OTHER_COLLECTION.BANK_REFERENCE_DUPLICATE";
    public const string IncomeCategoryNotFound = "FI.OTHER_COLLECTION.INCOME_CATEGORY_NOT_FOUND";
    public const string IncomeCategoryInactive = "FI.OTHER_COLLECTION.INCOME_CATEGORY_INACTIVE";
    /// <summary>422: an Expense category cannot classify income (BR-FI-051/052).</summary>
    public const string IncomeCategoryNotIncome = "FI.OTHER_COLLECTION.INCOME_CATEGORY_NOT_INCOME";
    public const string FundAccountNotFound = "FI.OTHER_COLLECTION.FUND_ACCOUNT_NOT_FOUND";
    public const string FundAccountInactive = "FI.OTHER_COLLECTION.FUND_ACCOUNT_INACTIVE";
    /// <summary>422: other collections are base-currency only (BR-FI-051, BR-FI-058 excludes FX).</summary>
    public const string FundAccountCurrencyMismatch = "FI.OTHER_COLLECTION.FUND_ACCOUNT_CURRENCY_MISMATCH";
    public const string BaseCurrencyMissing = "FI.OTHER_COLLECTION.BASE_CURRENCY_MISSING";
}

/// <summary>
/// WU-FI-007a3: other collection Draft create, versioned replace, soft delete and detail read (BR-FI-051/054/056).
/// Mirrors <see cref="OtherPaymentDocumentService"/>. Edit and delete accept Draft or Rejected only; an edited Rejected
/// document returns to Draft. Company-wide data scope like other FI documents (ADR-075). Writes lock the row (UPDLOCK)
/// before the version check. The deposit reference is checked against live Drafts and the permanent Posted source;
/// the filtered unique index (2601/2627) and the Draft trigger (SQL 51073) still decide concurrent writes and map to
/// the same named 409. Creates no GL, AR receivable, allocation, unapplied cash or credit exposure (BR-FI-055);
/// submission and posting come in WU-FI-007a4/007b.
/// </summary>
public sealed class OtherCollectionDocumentService(MyErpDbContext db, ICurrentCompany currentCompany,
    ICurrentAuthorization authorization, INumberGenerator numbers, ICurrencyLookup currencies,
    IFundAccountLookup funds, IIncomeExpenseCategoryLookup categories, IClock clock)
{
    public const string DocumentType = "AR.OTHER_COLLECTION";
    public const string ViewPermission = "AR.OTHER_COLLECTION.VIEW";
    public const string CreatePermission = "AR.OTHER_COLLECTION.CREATE";
    public const string EditPermission = "AR.OTHER_COLLECTION.EDIT";
    public const string DeletePermission = "AR.OTHER_COLLECTION.DELETE";
    /// <summary>Submit/withdraw (WU-FI-007b1, ADR-259); final approval is decided by SYS <c>SYS.APPROVAL.PROCESS</c>.</summary>
    public const string SubmitPermission = "AR.OTHER_COLLECTION.SUBMIT";
    public const int PayerMaxLength = 200;
    public const int RemarkMaxLength = 500;
    /// <summary>SQL error raised by <c>tr_ar_other_collection_doc_posted_reference</c> (WU-FI-007a2).</summary>
    internal const int PostedReferenceGuardError = 51073;

    public async Task<OtherCollectionDocumentDetail> CreateAsync(OtherCollectionDocumentInput input,
        CancellationToken token = default)
    {
        var companyId = await AuthorizeAsync(CreatePermission, token);
        var clean = Validate(input);
        var currency = await PrepareAsync(clean, token);
        long id;
        await using (var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token))
        {
            try
            {
                await EnsureReferenceFreeAsync(companyId, clean, null, token);
                var document = new OtherCollectionDocument
                {
                    CompanyId = companyId,
                    DocumentNo = await numbers.NextAsync(DocumentType, clean.BusinessDate, token),
                    Currency = currency,
                    PayerDescription = clean.PayerDescription!,
                    BankReference = clean.BankReference!,
                };
                Apply(document, clean);
                db.Add(document);
                await db.SaveChangesAsync(token);
                await transaction.CommitAsync(token);
                id = document.Id;
            }
            catch (Exception ex)
            {
                await RollbackAsync(transaction);
                throw Translate(ex);
            }
        }
        return await ReadAsync(id, token);
    }

    public async Task<OtherCollectionDocumentDetail> ReplaceAsync(long id, int version,
        OtherCollectionDocumentInput input, CancellationToken token = default)
    {
        var companyId = await AuthorizeAsync(EditPermission, token);
        var clean = Validate(input);
        await using (var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token))
        {
            try
            {
                var document = await LoadEditableAsync(companyId, id, version, token);
                var currency = await PrepareAsync(clean, token);
                await EnsureReferenceFreeAsync(companyId, clean, id, token);
                Apply(document, clean);
                document.Currency = currency;
                document.Status = OtherCollectionDocumentStatus.Draft;
                // A zero-change save is still a Draft save: mark it so version and audit advance consistently.
                db.Entry(document).Property(x => x.Remark).IsModified = true;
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

    /// <summary>Soft delete: keeps the number history and releases the live reference (BR-FI-056).</summary>
    public async Task DeleteAsync(long id, int version, CancellationToken token = default)
    {
        var companyId = await AuthorizeAsync(DeletePermission, token);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
        try
        {
            var document = await LoadEditableAsync(companyId, id, version, token);
            document.IsDeleted = true;
            document.DeletedAt = clock.LocalNow;
            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
        }
        catch (Exception ex)
        {
            await RollbackAsync(transaction);
            throw Translate(ex);
        }
    }

    public async Task<OtherCollectionDocumentDetail> GetAsync(long id, CancellationToken token = default)
    {
        await AuthorizeAsync(ViewPermission, token);
        return await ReadAsync(id, token);
    }

    /// <summary>400 for every invalid field at once; returns the input with trimmed text (blank remark → null).</summary>
    internal static OtherCollectionDocumentInput Validate(OtherCollectionDocumentInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        void Fail(string field, string message) => errors.TryAdd(field, [message]);
        var payer = input.PayerDescription?.Trim();
        var reference = input.BankReference?.Trim();
        var remark = string.IsNullOrWhiteSpace(input.Remark) ? null : input.Remark.Trim();
        if (string.IsNullOrEmpty(payer) || payer.Length > PayerMaxLength || payer.Any(char.IsControl))
            Fail("payerDescription", "Payer is required, at most 200 characters, without control characters.");
        if (input.IncomeCategoryId <= 0) Fail("incomeCategoryId", "Income category is required.");
        if (input.BankAccountId <= 0) Fail("bankAccountId", "Fund account is required.");
        if (!CollectionReceiptPostingRules.IsCanonicalBankReference(reference))
            Fail("bankReference", "Deposit reference is required, at most 50 characters, without control characters.");
        if (input.BusinessDate == default) Fail("businessDate", "Business date is required.");
        if (input.Amount <= 0m || input.Amount > CollectionReceiptDocumentService.MaxAmount
            || decimal.Round(input.Amount, 4) != input.Amount)
            Fail("amount", "Amount must be greater than 0 and at most 999,999,999,999,999.9999 with at most 4 decimals.");
        if (remark is { Length: > RemarkMaxLength }) Fail("remark", "Remark must be at most 500 characters.");
        if (errors.Count > 0) throw new RequestValidationException(errors);
        return input with { PayerDescription = payer, BankReference = reference, Remark = remark };
    }

    private Task<long> AuthorizeAsync(string permission, CancellationToken token) =>
        FinanceAccess.RequireAsync(currentCompany, authorization, permission, token);

    /// <summary>
    /// MD checks through public contracts (ADR-041): base currency, active Income category and active base-currency
    /// fund account of the current company. Foreign-company IDs look missing (422, not a leak of existence).
    /// </summary>
    internal async Task<string> PrepareAsync(OtherCollectionDocumentInput input, CancellationToken token)
    {
        var baseCurrency = (await currencies.GetBaseCurrencyAsync(token))?.Code
            ?? throw new BusinessRuleException(OtherCollectionDocumentErrors.BaseCurrencyMissing,
                "The company base currency is not set.");
        var category = await categories.FindByIdAsync(input.IncomeCategoryId, token)
            ?? throw new BusinessRuleException(OtherCollectionDocumentErrors.IncomeCategoryNotFound,
                "The income category does not exist in the current company.");
        if (category.Direction != IncomeExpenseDirection.Income)
            throw new BusinessRuleException(OtherCollectionDocumentErrors.IncomeCategoryNotIncome,
                "Choose an income category; expense categories cannot classify a collection.");
        if (!category.IsActive)
            throw new BusinessRuleException(OtherCollectionDocumentErrors.IncomeCategoryInactive,
                "The income category is inactive.");
        var fund = await funds.FindByIdAsync(input.BankAccountId, token)
            ?? throw new BusinessRuleException(OtherCollectionDocumentErrors.FundAccountNotFound,
                "The fund account does not exist in the current company.");
        if (!fund.IsActive)
            throw new BusinessRuleException(OtherCollectionDocumentErrors.FundAccountInactive,
                "The fund account is inactive.");
        if (!string.Equals(fund.CurrencyCode, baseCurrency, StringComparison.Ordinal))
            throw new BusinessRuleException(OtherCollectionDocumentErrors.FundAccountCurrencyMismatch,
                "Other collections are recorded in the company base currency; choose a fund account in that currency.");
        return baseCurrency;
    }

    private static void Apply(OtherCollectionDocument document, OtherCollectionDocumentInput input)
    {
        document.PayerDescription = input.PayerDescription!;
        document.IncomeCategoryId = input.IncomeCategoryId;
        document.BankAccountId = input.BankAccountId;
        document.BankReference = input.BankReference!;
        document.BusinessDate = input.BusinessDate;
        document.Amount = input.Amount;
        document.Remark = input.Remark;
    }

    /// <summary>Locks the live row first, then 404 → 409 (version) → 422 (status).</summary>
    private async Task<OtherCollectionDocument> LoadEditableAsync(long companyId, long id, int version,
        CancellationToken token)
    {
        await db.Database.SqlQueryRaw<long>(
            "SELECT [id] AS [Value] FROM dbo.ar_other_collection_doc WITH (UPDLOCK, HOLDLOCK) " +
            "WHERE [id] = {0} AND [company_id] = {1} AND [is_deleted] = 0",
            id, companyId).ToListAsync(token);
        var document = await db.Set<OtherCollectionDocument>().SingleOrDefaultAsync(x => x.Id == id, token)
            ?? throw new NotFoundException(OtherCollectionDocumentErrors.NotFound, "Other collection", id);
        if (version < 1 || document.Version != version) throw new ConflictException();
        if (document.Status is not (OtherCollectionDocumentStatus.Draft or OtherCollectionDocumentStatus.Rejected))
            throw new BusinessRuleException(OtherCollectionDocumentErrors.InvalidStatus,
                "Only a Draft or Rejected other collection can be changed or deleted.");
        return document;
    }

    /// <summary>
    /// Friendly 409 before the write: another live Draft or a Posted source of the same company/bank uses the
    /// reference (SQL default collation compares case-insensitively, like the index and trigger).
    /// </summary>
    private async Task EnsureReferenceFreeAsync(long companyId, OtherCollectionDocumentInput input, long? selfId,
        CancellationToken token)
    {
        var reference = input.BankReference!;
        var used = await db.Set<OtherCollectionDocument>().AsNoTracking().AnyAsync(x =>
                x.CompanyId == companyId && x.BankAccountId == input.BankAccountId && x.BankReference == reference
                && (selfId == null || x.Id != selfId), token)
            || await db.Set<OtherCollectionSource>().AsNoTracking().AnyAsync(x =>
                x.CompanyId == companyId && x.BankAccountId == input.BankAccountId && x.BankReference == reference
                && (selfId == null || x.SourceId != selfId), token);
        if (used) throw ReferenceConflict();
    }

    private static ConflictException ReferenceConflict() =>
        new(OtherCollectionDocumentErrors.BankReferenceDuplicate,
            "This deposit reference is already used for the fund account.");

    /// <summary>
    /// A trigger THROW dooms the SQL transaction; rolling back a server-completed transaction must not hide the
    /// original error.
    /// </summary>
    private async Task RollbackAsync(Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction)
    {
        try
        {
            await transaction.RollbackAsync(CancellationToken.None);
        }
        catch (InvalidOperationException)
        {
            // Already rolled back by SQL Server (XACT_ABORT inside the trigger).
        }
        db.ChangeTracker.Clear();
    }

    internal static Exception Translate(Exception ex) => ex switch
    {
        DbUpdateConcurrencyException => new ConflictException(),
        DbUpdateException { InnerException: SqlException { Number: PostedReferenceGuardError } } => ReferenceConflict(),
        DbUpdateException { InnerException: SqlException { Number: 2601 or 2627 } sql }
            when sql.Message.Contains("bank_reference", StringComparison.OrdinalIgnoreCase) => ReferenceConflict(),
        _ => ex,
    };

    private async Task<OtherCollectionDocumentDetail> ReadAsync(long id, CancellationToken token)
    {
        var x = await db.Set<OtherCollectionDocument>().AsNoTracking().SingleOrDefaultAsync(d => d.Id == id, token)
            ?? throw new NotFoundException(OtherCollectionDocumentErrors.NotFound, "Other collection", id);
        var category = await categories.FindByIdAsync(x.IncomeCategoryId, token);
        var fund = await funds.FindByIdAsync(x.BankAccountId, token);
        var journalId = x.Status == OtherCollectionDocumentStatus.Posted
            ? await db.Set<OtherCollectionSource>().AsNoTracking()
                .Where(s => s.SourceType == OtherCollectionSource.CollectionType && s.SourceId == x.Id)
                .Select(s => (long?)s.GlJournalId).SingleOrDefaultAsync(token)
            : null;
        return new(x.Id, x.DocumentNo, x.PayerDescription, x.IncomeCategoryId, category?.Code, category?.Name,
            x.BankAccountId, fund?.Code, fund?.Name, x.BankReference, x.BusinessDate, x.Currency, x.Amount, x.Remark,
            x.Status, x.Version, x.CreatedAt, x.CreatedBy, x.UpdatedAt, x.UpdatedBy, journalId);
    }
}
