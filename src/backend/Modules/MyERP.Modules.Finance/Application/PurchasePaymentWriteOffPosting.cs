using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using MyERP.Modules.Finance.Domain;

namespace MyERP.Modules.Finance.Application;

/// <summary>
/// Caller's posting claim for one saved purchase payment write-off (WU-FI-006a4c, ADR-253): settlement document ID, the
/// supplier and version the caller read, and <see cref="PurchasePaymentWriteOffFingerprint"/> of that read. Amounts,
/// payables, accounts and actor are never taken from the caller.
/// </summary>
public sealed record PurchasePaymentWriteOffPostingCommand(
    long CompanyId, long SettlementId, long SupplierId, int SourceVersion, string? Fingerprint);

/// <summary>One posted allocation and the payable's open base amount after it (or, on replay, now).</summary>
public sealed record PurchasePaymentWriteOffAllocationReceipt(long PayableId, decimal Amount, decimal PayableOpenBaseAmount);

/// <summary>
/// Committed (or, before the caller commits, pending) write-off: the settlement row, its journal, the payment it consumed
/// (document ID and <c>ap_payment_source</c> row ID with the unapplied amount when read) and the allocations in
/// ascending payable ID order.
/// </summary>
public sealed record PurchasePaymentWriteOffPostingReceipt(
    long CompanyId, long SettlementId, long SupplierId, int SourceVersion, string Fingerprint, string BaseCurrency,
    decimal TotalAmount, long PaymentId, long PaymentSourceRowId, decimal PaymentUnappliedAmount, long SettlementRowId,
    long JournalId, IReadOnlyList<PurchasePaymentWriteOffAllocationReceipt> Allocations);

/// <summary>
/// Posted/<c>Changed=true</c>: rows written in the caller's transaction. Unchanged: identical committed claim, nothing
/// written. Rejected: nothing written and the caller's transaction is still open. Fault: the caller's whole transaction
/// has been rolled back. <c>InvalidLine</c>: journal line 1 AP control, 2 unapplied-payment clearing.
/// <c>LineErrors</c>: every rejected allocation line (<see cref="PurchasePaymentWriteOffPostingErrors.AllocationInvalid"/>).
/// </summary>
public sealed record PurchasePaymentWriteOffPostingResult(
    PurchasePaymentPostingOutcomeKind Kind, bool Changed, int HttpStatus, string? ErrorCode = null,
    int? InvalidLine = null, PurchasePaymentWriteOffPostingReceipt? Receipt = null,
    IReadOnlyList<PurchasePaymentSettlementLineError>? LineErrors = null);

/// <summary>Stable FI purchase payment write-off posting error codes (front-end i18n keys).</summary>
public static class PurchasePaymentWriteOffPostingErrors
{
    /// <summary>400: non-positive IDs/version or a non-canonical fingerprint.</summary>
    public const string InvalidInput = "FI.PAYMENT_WRITEOFF_POSTING.INVALID_INPUT";
    /// <summary>404: missing document, another company, or a command for another company.</summary>
    public const string SourceNotFound = "FI.PAYMENT_WRITEOFF_POSTING.SOURCE_NOT_FOUND";
    /// <summary>422: the saved write-off is not Approved (Draft, Pending, Rejected, deleted, or Posted without a row).</summary>
    public const string SourceNotPostable = "FI.PAYMENT_WRITEOFF_POSTING.SOURCE_NOT_POSTABLE";
    /// <summary>409: the command's supplier, version or fingerprint differs from the saved document (stale read).</summary>
    public const string SourceMismatch = "FI.PAYMENT_WRITEOFF_POSTING.SOURCE_MISMATCH";
    /// <summary>409: FI already posted this write-off with another supplier, version or fingerprint.</summary>
    public const string SourceConflict = "FI.PAYMENT_WRITEOFF_POSTING.SOURCE_CONFLICT";
    /// <summary>422: the saved currency is not the base currency, the total is not the line sum, or lines are unusable.</summary>
    public const string InvalidSource = "FI.PAYMENT_WRITEOFF_POSTING.INVALID_SOURCE";
    /// <summary>422: the referenced payment is not posted in the company.</summary>
    public const string PaymentNotPosted = "FI.PAYMENT_WRITEOFF_POSTING.PAYMENT_NOT_POSTED";
    /// <summary>422: the posted payment has another supplier or currency, or is dated after the write-off.</summary>
    public const string PaymentMismatch = "FI.PAYMENT_WRITEOFF_POSTING.PAYMENT_MISMATCH";
    /// <summary>422: the write-off total exceeds the payment's committed unapplied amount.</summary>
    public const string PaymentInsufficient = "FI.PAYMENT_WRITEOFF_POSTING.PAYMENT_INSUFFICIENT";
    /// <summary>422 with <c>LineErrors</c>: one or more payables are missing, mismatched, later, or over-allocated.</summary>
    public const string AllocationInvalid = "FI.PAYMENT_WRITEOFF_POSTING.ALLOCATION_INVALID";
    /// <summary>422: no usable <c>gl_purchase_payment_account_map</c> row for the company.</summary>
    public const string MappingMissing = "FI.PAYMENT_WRITEOFF_POSTING.MAPPING_MISSING";
    /// <summary>422 with the journal line: an account is missing, inactive or not postable.</summary>
    public const string AccountInvalid = "FI.PAYMENT_WRITEOFF_POSTING.ACCOUNT_INVALID";
    /// <summary>409: another transaction holds the supplier, payment, payable or write-off key; retry later.</summary>
    public const string LockTimeout = "FI.PAYMENT_WRITEOFF_POSTING.LOCK_TIMEOUT";
    /// <summary>500: GL already holds the source key without an FI settlement row; transaction rolled back.</summary>
    public const string InconsistentState = "FI.PAYMENT_WRITEOFF_POSTING.INCONSISTENT_STATE";
    /// <summary>500: writing the FI settlement, allocations, balances or Posted status failed; transaction rolled back.</summary>
    public const string WriteFailed = "FI.PAYMENT_WRITEOFF_POSTING.WRITE_FAILED";
}

/// <summary>
/// WU-FI-006a4c (ADR-253; BR-FI-043/045/046/047): posts one Approved purchase payment write-off inside the caller's open
/// SQL transaction on the scoped DbContext. Lock order: supplier key → FI replay check → document re-read under UPDLOCK →
/// payment key <c>ap_payment:{company}:{payment}</c> → payable keys <c>ap_payable:{company}:{payable}</c> ascending →
/// write-off key <c>ap_payment_writeoff:{company}:{settlement}</c> → committed balances re-checked with the Draft rules →
/// GL joined posting (Dr AP control, Cr unapplied-payment clearing) → <c>ap_payment_settlement</c>,
/// <c>ap_payment_allocation</c>, payment unapplied and payable open decreased, document Posted. Calling without an open
/// transaction is a programming error (<see cref="InvalidOperationException"/>).
/// </summary>
public interface IPurchasePaymentWriteOffPostingService
{
    Task<PurchasePaymentWriteOffPostingResult> PostInCurrentTransactionAsync(
        PurchasePaymentWriteOffPostingCommand? command, CancellationToken cancellationToken = default);
}

/// <summary>
/// Versioned canonical hash of the saved write-off fields the posting writes: company, document ID, supplier, business
/// date, currency, payment document ID, total (4 decimals) and every line (payable ID, amount) in line order. Status,
/// number, remark, custom fields and audit fields are excluded. Length-prefixed.
/// Result: <c>FI-PAYMENT-WRITEOFF-v1:</c> + 64 lowercase hex characters.
/// </summary>
public static class PurchasePaymentWriteOffFingerprint
{
    public const string Prefix = "FI-PAYMENT-WRITEOFF-v1:";

    public static string Create(PurchasePaymentSettlementDocument document,
        IEnumerable<PurchasePaymentSettlementDocumentLine> lines)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(lines);
        var canonical = new StringBuilder(Prefix);
        Add(canonical, document.CompanyId.ToString(CultureInfo.InvariantCulture));
        Add(canonical, document.Id.ToString(CultureInfo.InvariantCulture));
        Add(canonical, document.SupplierId.ToString(CultureInfo.InvariantCulture));
        Add(canonical, document.BusinessDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        Add(canonical, document.Currency);
        Add(canonical, document.PaymentId.ToString(CultureInfo.InvariantCulture));
        Add(canonical, document.TotalAmount.ToString("0.0000", CultureInfo.InvariantCulture));
        var ordered = lines.OrderBy(x => x.LineNo).ToArray();
        Add(canonical, ordered.Length.ToString(CultureInfo.InvariantCulture));
        foreach (var line in ordered)
        {
            Add(canonical, line.PayableId.ToString(CultureInfo.InvariantCulture));
            Add(canonical, line.Amount.ToString("0.0000", CultureInfo.InvariantCulture));
        }
        return Prefix + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonical.ToString())));
    }

    private static void Add(StringBuilder builder, string value) =>
        builder.Append(value.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(value);
}

/// <summary>Pure checks of the purchase payment write-off posting (no I/O).</summary>
public static class PurchasePaymentWriteOffPostingRules
{
    public static bool IsWellFormed(PurchasePaymentWriteOffPostingCommand? command) =>
        command is { CompanyId: > 0, SettlementId: > 0, SupplierId: > 0, SourceVersion: > 0 }
        && SalesInvoicePostingRules.IsCanonicalFingerprint(command.Fingerprint);

    /// <summary>Only a non-deleted Approved document may post (the approval workflow is the caller).</summary>
    public static bool IsPostable(PurchasePaymentSettlementDocument document) =>
        !document.IsDeleted && document.Status == PurchasePaymentSettlementDocumentStatus.Approved;

    /// <summary>
    /// Saved content usable for posting: a business date, base currency, a payment, 1–1000 lines numbered 1..n in
    /// ascending distinct payable ID order with positive decimal(19,4) amounts, and a total equal to the line sum.
    /// </summary>
    public static bool IsUsable(PurchasePaymentSettlementDocument document,
        IReadOnlyList<PurchasePaymentSettlementDocumentLine> lines, string? baseCurrency)
    {
        if (document.BusinessDate == default || document.PaymentId <= 0 || document.SupplierId <= 0
            || !SalesInvoicePostingRules.IsCurrency(baseCurrency)
            || !string.Equals(document.Currency, baseCurrency, StringComparison.Ordinal)
            || lines.Count is 0 or > PurchasePaymentSettlementDraftService.MaxLines)
            return false;
        for (var i = 0; i < lines.Count; i++)
        {
            if (lines[i].LineNo != i + 1 || lines[i].PayableId <= 0
                || !SalesInvoicePostingRules.IsMoney(lines[i].Amount) || lines[i].Amount <= 0m
                || (i > 0 && lines[i].PayableId <= lines[i - 1].PayableId))
                return false;
        }
        return SalesInvoicePostingRules.IsMoney(document.TotalAmount)
               && document.TotalAmount == lines.Sum(x => x.Amount);
    }

    /// <summary>
    /// Maps a Draft payment check code to the posting code; a payment of another supplier is a mismatch too.
    /// </summary>
    public static string? CheckPayment(PurchasePaymentSettlementPayment? payment, long supplierId, string baseCurrency,
        DateOnly businessDate, decimal total)
    {
        if (payment is not null && payment.SupplierId != supplierId)
            return PurchasePaymentWriteOffPostingErrors.PaymentMismatch;
        return PurchasePaymentSettlementDraftService.CheckPayment(payment, baseCurrency, businessDate, total) switch
        {
            null => null,
            PurchasePaymentSettlementErrors.PaymentNotPosted => PurchasePaymentWriteOffPostingErrors.PaymentNotPosted,
            PurchasePaymentSettlementErrors.PaymentInsufficient => PurchasePaymentWriteOffPostingErrors.PaymentInsufficient,
            _ => PurchasePaymentWriteOffPostingErrors.PaymentMismatch,
        };
    }

    /// <summary>
    /// New open document-currency amount of a payable after a base allocation (ADR-253): a base-currency payable
    /// decreases by the same amount; a foreign-currency payable keeps its open/open-base ratio rounded to 4 decimals
    /// (away from zero), is 0 exactly when the open base amount reaches 0, and never drops to 0 while base remains.
    /// </summary>
    public static decimal NextOpenAmount(decimal openAmount, decimal openBaseAmount, decimal allocation,
        bool sameCurrency)
    {
        var nextBase = openBaseAmount - allocation;
        if (nextBase <= 0m)
            return 0m;
        if (sameCurrency)
            return openAmount - allocation;
        var scaled = decimal.Round(openAmount * nextBase / openBaseAmount, 4, MidpointRounding.AwayFromZero);
        return Math.Clamp(scaled, 0.0001m, openAmount);
    }
}
