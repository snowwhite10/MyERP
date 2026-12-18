using System.Data;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Contracts;
using MyERP.Modules.Finance.Infrastructure;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Numbering;
using MyERP.Shared.Security;
using MyERP.Shared.Time;

namespace MyERP.Modules.Finance.Application;

/// <summary>One requested allocation: FI posted payable ID and the positive base amount to settle.</summary>
public sealed record PurchasePaymentSettlementLineInput(long PayableId,
    [property: System.Text.Json.Serialization.JsonNumberHandling(System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString)]
    decimal Amount);

/// <summary>
/// Client-editable write-off fields (REQ_F4116.6.2). <see cref="PaymentId"/> is the FI purchase payment document ID of a
/// Posted payment; supplier, currency (MD base), total (line sum), number, status and actor are server-derived.
/// </summary>
public sealed record PurchasePaymentSettlementDraftInput(long PaymentId, DateOnly BusinessDate,
    IReadOnlyList<PurchasePaymentSettlementLineInput>? Lines, string? Remark);

/// <summary>
/// A saved line; <see cref="PayableOpenAmount"/> is the payable's current open base amount when read,
/// <see cref="PostingDate"/> the payable's posting date and <see cref="PurchaseInvoiceId"/> the PUR purchase invoice ID
/// it came from (FI source snapshot, WU-FI-006c5).
/// </summary>
public sealed record PurchasePaymentSettlementLineDetail(int LineNo, long PayableId, decimal Amount,
    decimal PayableOpenAmount, DateOnly PostingDate, long PurchaseInvoiceId, string? SourceDocumentNo = null);

/// <summary>Saved write-off Draft with the referenced payment's number and current unapplied amount.</summary>
public sealed record PurchasePaymentSettlementDraftDetail(long Id, string DocumentNo, long SupplierId,
    string? SupplierCode, string? SupplierName, DateOnly BusinessDate, string Currency, long PaymentId,
    string? PaymentDocumentNo, decimal? PaymentUnappliedAmount, decimal TotalAmount, string? Remark,
    PurchasePaymentSettlementDocumentStatus Status, int Version,
    IReadOnlyList<PurchasePaymentSettlementLineDetail> Lines);

/// <summary>A rejected line: 1-based document line (payable ID order), payable ID and a reason code.</summary>
public sealed record PurchasePaymentSettlementLineError(int Line, long PayableId, string Reason);

/// <summary>Posted payment balance as read for a Draft check.</summary>
public sealed record PurchasePaymentSettlementPayment(long SupplierId, string BaseCurrency, DateOnly BusinessDate,
    decimal UnappliedAmount);

/// <summary>Posted payable balance as read for a Draft check.</summary>
public sealed record PurchasePaymentSettlementPayable(long Id, long SupplierId, string BaseCurrency,
    decimal OpenBaseAmount, DateOnly PostingDate);

public static class PurchasePaymentSettlementErrors
{
    public const string NotFound = "FI.PAYMENT_SETTLEMENT.NOT_FOUND";
    public const string InvalidStatus = "FI.PAYMENT_SETTLEMENT.INVALID_STATUS";
    public const string PaymentNotPosted = "FI.PAYMENT_SETTLEMENT.PAYMENT_NOT_POSTED";
    public const string PaymentMismatch = "FI.PAYMENT_SETTLEMENT.PAYMENT_MISMATCH";
    public const string PaymentInsufficient = "FI.PAYMENT_SETTLEMENT.PAYMENT_INSUFFICIENT";
    public const string AllocationInvalid = "FI.PAYMENT_SETTLEMENT.ALLOCATION_INVALID";
}

public static class PurchasePaymentSettlementLineReasons
{
    public const string PayableNotFound = "FI.PAYMENT_SETTLEMENT.LINE.PAYABLE_NOT_FOUND";
    public const string PayableMismatch = "FI.PAYMENT_SETTLEMENT.LINE.PAYABLE_MISMATCH";
    public const string PayableAfterSettlement = "FI.PAYMENT_SETTLEMENT.LINE.PAYABLE_AFTER_SETTLEMENT";
    public const string ExceedsOpen = "FI.PAYMENT_SETTLEMENT.LINE.EXCEEDS_OPEN";
}

/// <summary>
/// WU-FI-006a3: purchase payment write-off Draft create, versioned replace (lines replaced as a whole), soft delete and
/// detail read (BR-FI-044/049). The payment must be Posted; payables must be Posted FI payables of the payment's supplier
/// in the base currency, dated on or before the settlement, each within its open amount; the total cannot exceed the
/// payment's unapplied amount. Draft saving changes no GL, payment or AP balance; final approval re-checks under locks.
/// </summary>
public sealed class PurchasePaymentSettlementDraftService(MyErpDbContext db, ICurrentCompany currentCompany,
    ICurrentAuthorization authorization, INumberGenerator numbers, ICurrencyLookup currencies,
    ISupplierSelectionOptions supplierOptions, IClock clock,
    IEnumerable<IFinancePurchaseInvoiceNumberSource> invoiceNumbers)
{
    public const string DocumentType = "AP.SETTLEMENT";
    public const string ViewPermission = "AP.SETTLEMENT.VIEW";
    public const string CreatePermission = "AP.SETTLEMENT.CREATE";
    public const string EditPermission = "AP.SETTLEMENT.EDIT";
    public const string DeletePermission = "AP.SETTLEMENT.DELETE";
    /// <summary>Submit/withdraw (<see cref="PurchasePaymentSettlementSubmissionService"/>, WU-FI-006b2).</summary>
    public const string SubmitPermission = "AP.SETTLEMENT.SUBMIT";
    public const int MaxLines = 1000;
    public const string LineErrorsExtension = "lineErrors";

    public async Task<PurchasePaymentSettlementDraftDetail> CreateAsync(PurchasePaymentSettlementDraftInput input,
        CancellationToken token = default)
    {
        var companyId = await FinanceAccess.RequireAsync(currentCompany, authorization, CreatePermission, token);
        var clean = Validate(input);
        long id;
        await using (var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token))
        {
            try
            {
                var (supplierId, currency) = await PrepareAsync(companyId, clean, token);
                var document = new PurchasePaymentSettlementDocument
                {
                    CompanyId = companyId,
                    DocumentNo = await numbers.NextAsync(DocumentType, clean.BusinessDate, token),
                    Currency = currency,
                };
                Apply(document, clean, supplierId, currency);
                db.Add(document);
                await db.SaveChangesAsync(token);
                AddLines(companyId, document.Id, clean.Lines!);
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

    public async Task<PurchasePaymentSettlementDraftDetail> ReplaceAsync(long id, int version,
        PurchasePaymentSettlementDraftInput input, CancellationToken token = default)
    {
        var companyId = await FinanceAccess.RequireAsync(currentCompany, authorization, EditPermission, token);
        var clean = Validate(input);
        await using (var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token))
        {
            try
            {
                var document = await LoadEditableAsync(companyId, id, version, token);
                var (supplierId, currency) = await PrepareAsync(companyId, clean, token);
                Apply(document, clean, supplierId, currency);
                document.Status = PurchasePaymentSettlementDocumentStatus.Draft;
                db.Entry(document).Property(x => x.Remark).IsModified = true;
                db.RemoveRange(await db.Set<PurchasePaymentSettlementDocumentLine>()
                    .Where(x => x.SettlementDocumentId == id).ToListAsync(token));
                await db.SaveChangesAsync(token);
                AddLines(companyId, id, clean.Lines!);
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

    /// <summary>Soft delete of a Draft/Rejected write-off; keeps the number history and the lines.</summary>
    public async Task DeleteAsync(long id, int version, CancellationToken token = default)
    {
        var companyId = await FinanceAccess.RequireAsync(currentCompany, authorization, DeletePermission, token);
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

    public async Task<PurchasePaymentSettlementDraftDetail> GetAsync(long id, CancellationToken token = default)
    {
        await FinanceAccess.RequireAsync(currentCompany, authorization, ViewPermission, token);
        return await ReadAsync(id, token);
    }

    /// <summary>
    /// 400 for every invalid field at once (line fields as <c>lines[i].payableId</c>／<c>lines[i].amount</c> in request
    /// order); returns lines in ascending payable ID order and a trimmed remark (blank → null).
    /// </summary>
    public static PurchasePaymentSettlementDraftInput Validate(PurchasePaymentSettlementDraftInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        void Fail(string field, string message) => errors.TryAdd(field, [message]);
        var remark = string.IsNullOrWhiteSpace(input.Remark) ? null : input.Remark.Trim();
        if (input.PaymentId <= 0) Fail("paymentId", "Payment is required.");
        if (input.BusinessDate == default) Fail("businessDate", "Business date is required.");
        if (remark is { Length: > 500 }) Fail("remark", "Remark must be at most 500 characters.");
        var lines = input.Lines ?? [];
        if (lines.Count is 0 or > MaxLines)
            Fail("lines", "A write-off needs 1 to 1000 lines.");
        else
        {
            var seen = new HashSet<long>();
            decimal total = 0m;
            for (var i = 0; i < lines.Count; i++)
            {
                var line = lines[i];
                if (line is null)
                {
                    Fail($"lines[{i}]", "Line is required.");
                    continue;
                }
                if (line.PayableId <= 0) Fail($"lines[{i}].payableId", "Payable is required.");
                else if (!seen.Add(line.PayableId))
                    Fail($"lines[{i}].payableId", "Each payable may appear only once.");
                if (line.Amount <= 0m || line.Amount > CollectionReceiptDocumentService.MaxAmount
                    || decimal.Round(line.Amount, 4) != line.Amount)
                    Fail($"lines[{i}].amount",
                        "Amount must be greater than 0 and at most 999,999,999,999,999.9999 with at most 4 decimals.");
                else
                    total += line.Amount;
            }
            if (total > CollectionReceiptDocumentService.MaxAmount)
                Fail("lines", "The write-off total must be at most 999,999,999,999,999.9999.");
        }
        if (errors.Count > 0) throw new RequestValidationException(errors);
        return input with { Lines = lines.OrderBy(x => x.PayableId).ToArray(), Remark = remark };
    }

    /// <summary>Payment-level check: null when usable, otherwise the error code.</summary>
    public static string? CheckPayment(PurchasePaymentSettlementPayment? payment, string baseCurrency,
        DateOnly businessDate, decimal total)
    {
        if (payment is null) return PurchasePaymentSettlementErrors.PaymentNotPosted;
        if (!string.Equals(payment.BaseCurrency, baseCurrency, StringComparison.Ordinal)
            || payment.BusinessDate > businessDate)
            return PurchasePaymentSettlementErrors.PaymentMismatch;
        return total > payment.UnappliedAmount ? PurchasePaymentSettlementErrors.PaymentInsufficient : null;
    }

    /// <summary>Line checks in the given (payable ID) order; every bad line is reported at once.</summary>
    public static IReadOnlyList<PurchasePaymentSettlementLineError> CheckLines(long supplierId, string baseCurrency,
        DateOnly businessDate, IReadOnlyList<PurchasePaymentSettlementLineInput> lines,
        IReadOnlyDictionary<long, PurchasePaymentSettlementPayable> payables)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(payables);
        var errors = new List<PurchasePaymentSettlementLineError>();
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            var reason = !payables.TryGetValue(line.PayableId, out var payable)
                ? PurchasePaymentSettlementLineReasons.PayableNotFound
                : payable.SupplierId != supplierId
                  || !string.Equals(payable.BaseCurrency, baseCurrency, StringComparison.Ordinal)
                    ? PurchasePaymentSettlementLineReasons.PayableMismatch
                    : payable.PostingDate > businessDate
                        ? PurchasePaymentSettlementLineReasons.PayableAfterSettlement
                        : line.Amount > payable.OpenBaseAmount
                            ? PurchasePaymentSettlementLineReasons.ExceedsOpen
                            : null;
            if (reason is not null) errors.Add(new(i + 1, line.PayableId, reason));
        }
        return errors;
    }

    /// <summary>Draft payment and line checks (unlocked); also re-run on submit. Returns the supplier and base currency.</summary>
    internal async Task<(long SupplierId, string Currency)> PrepareAsync(long companyId,
        PurchasePaymentSettlementDraftInput input, CancellationToken token)
    {
        var baseCurrency = (await currencies.GetBaseCurrencyAsync(token))?.Code
            ?? throw new BusinessRuleException(PurchasePaymentDraftErrors.BaseCurrencyMissing,
                "The company base currency is not set.");
        var payment = await db.Set<PurchasePaymentSource>().AsNoTracking()
            .Where(x => x.CompanyId == companyId && x.SourceType == PurchasePaymentSource.PaymentType
                        && x.SourceId == input.PaymentId)
            .Select(x => new PurchasePaymentSettlementPayment(x.SupplierId, x.BaseCurrency, x.BusinessDate,
                x.UnappliedAmount))
            .SingleOrDefaultAsync(token);
        var lines = input.Lines!;
        if (CheckPayment(payment, baseCurrency, input.BusinessDate, lines.Sum(x => x.Amount)) is { } code)
            throw new BusinessRuleException(code, PaymentMessage(code));

        var ids = lines.Select(x => x.PayableId).ToArray();
        var payables = await db.Set<PostedPayable>().AsNoTracking()
            .Where(x => x.CompanyId == companyId && ids.Contains(x.Id))
            .Select(x => new PurchasePaymentSettlementPayable(x.Id, x.SupplierId, x.BaseCurrency, x.OpenBaseAmount,
                x.PostingDate))
            .ToDictionaryAsync(x => x.Id, token);
        var lineErrors = CheckLines(payment!.SupplierId, baseCurrency, input.BusinessDate, lines, payables);
        if (lineErrors.Count > 0)
            throw new BusinessRuleException(PurchasePaymentSettlementErrors.AllocationInvalid,
                "One or more lines cannot be settled.")
            {
                Extensions = new Dictionary<string, object?>(StringComparer.Ordinal) { [LineErrorsExtension] = lineErrors }
            };
        return (payment.SupplierId, baseCurrency);
    }

    private static string PaymentMessage(string code) => code switch
    {
        PurchasePaymentSettlementErrors.PaymentNotPosted => "The payment is not posted in the current company.",
        PurchasePaymentSettlementErrors.PaymentInsufficient => "The write-off total exceeds the payment's unapplied amount.",
        _ => "The payment is in another currency or is dated after the write-off.",
    };

    private static void Apply(PurchasePaymentSettlementDocument document, PurchasePaymentSettlementDraftInput input,
        long supplierId, string currency)
    {
        document.SupplierId = supplierId;
        document.BusinessDate = input.BusinessDate;
        document.Currency = currency;
        document.PaymentId = input.PaymentId;
        document.TotalAmount = input.Lines!.Sum(x => x.Amount);
        document.Remark = input.Remark;
    }

    private void AddLines(long companyId, long documentId, IReadOnlyList<PurchasePaymentSettlementLineInput> lines)
    {
        for (var i = 0; i < lines.Count; i++)
        {
            db.Add(new PurchasePaymentSettlementDocumentLine
            {
                CompanyId = companyId,
                SettlementDocumentId = documentId,
                LineNo = i + 1,
                PayableId = lines[i].PayableId,
                Amount = lines[i].Amount,
            });
        }
    }

    /// <summary>Locks the live row first, then 404 → 409 (version) → 422 (status).</summary>
    private async Task<PurchasePaymentSettlementDocument> LoadEditableAsync(long companyId, long id, int version,
        CancellationToken token)
    {
        await db.Database.SqlQueryRaw<long>(
            "SELECT [id] AS [Value] FROM dbo.ap_payment_settlement_doc WITH (UPDLOCK, HOLDLOCK) " +
            "WHERE [id] = {0} AND [company_id] = {1} AND [is_deleted] = 0", id, companyId).ToListAsync(token);
        var document = await db.Set<PurchasePaymentSettlementDocument>().SingleOrDefaultAsync(x => x.Id == id, token)
            ?? throw new NotFoundException(PurchasePaymentSettlementErrors.NotFound, "Payment write-off", id);
        if (version < 1 || document.Version != version) throw new ConflictException();
        if (document.Status is not (PurchasePaymentSettlementDocumentStatus.Draft
            or PurchasePaymentSettlementDocumentStatus.Rejected))
            throw new BusinessRuleException(PurchasePaymentSettlementErrors.InvalidStatus,
                "Only a Draft or Rejected write-off can be changed or deleted.");
        return document;
    }

    private static Exception Translate(Exception ex) => ex switch
    {
        DbUpdateConcurrencyException => new ConflictException(),
        _ => ex,
    };

    private async Task RollbackAsync(Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction)
    {
        try { await transaction.RollbackAsync(CancellationToken.None); }
        catch (InvalidOperationException) { /* SQL may already have aborted the transaction. */ }
        db.ChangeTracker.Clear();
    }

    private async Task<PurchasePaymentSettlementDraftDetail> ReadAsync(long id, CancellationToken token)
    {
        var x = await db.Set<PurchasePaymentSettlementDocument>().AsNoTracking()
            .SingleOrDefaultAsync(d => d.Id == id, token)
            ?? throw new NotFoundException(PurchasePaymentSettlementErrors.NotFound, "Payment write-off", id);
        var lines = await (
                from line in db.Set<PurchasePaymentSettlementDocumentLine>().AsNoTracking()
                join payable in db.Set<PostedPayable>().AsNoTracking()
                    on new { line.CompanyId, Id = line.PayableId } equals new { payable.CompanyId, payable.Id }
                join source in db.Set<PurchaseSource>().AsNoTracking()
                    on new { payable.CompanyId, Id = payable.PurchaseSourceId } equals new { source.CompanyId, source.Id }
                where line.SettlementDocumentId == id
                orderby line.LineNo
                select new PurchasePaymentSettlementLineDetail(line.LineNo, line.PayableId, line.Amount,
                    payable.OpenBaseAmount, payable.PostingDate, source.SourceId))
            .ToListAsync(token);
        var invoiceIds = lines.Select(line => line.PurchaseInvoiceId).Distinct().ToArray();
        if (invoiceIds.Length > 0 && PostingServiceSupport.SingleOrNull(invoiceNumbers) is { } numberSource)
        {
            var labels = await numberSource.GetInvoiceNumbersAsync(x.CompanyId, invoiceIds, token);
            lines = lines.Select(line => line with { SourceDocumentNo = labels.GetValueOrDefault(line.PurchaseInvoiceId) })
                .ToList();
        }
        var paymentNo = await db.Set<PurchasePaymentDocument>().AsNoTracking().IgnoreQueryFilters()
            .Where(p => p.CompanyId == x.CompanyId && p.Id == x.PaymentId).Select(p => p.DocumentNo)
            .SingleOrDefaultAsync(token);
        var unapplied = await db.Set<PurchasePaymentSource>().AsNoTracking()
            .Where(p => p.CompanyId == x.CompanyId && p.SourceType == PurchasePaymentSource.PaymentType
                        && p.SourceId == x.PaymentId)
            .Select(p => (decimal?)p.UnappliedAmount).SingleOrDefaultAsync(token);
        var supplier = (await supplierOptions.SavedAsync([x.SupplierId], token)).SingleOrDefault();
        return new(x.Id, x.DocumentNo, x.SupplierId, supplier?.Code, supplier?.Name, x.BusinessDate, x.Currency,
            x.PaymentId, paymentNo, unapplied, x.TotalAmount, x.Remark, x.Status, x.Version, lines);
    }
}
