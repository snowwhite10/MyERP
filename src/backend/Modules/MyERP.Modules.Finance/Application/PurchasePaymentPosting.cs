using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using MyERP.Modules.Finance.Domain;

namespace MyERP.Modules.Finance.Application;

/// <summary>
/// Caller's posting claim for one saved purchase payment (WU-FI-006a4b, ADR-252): document ID, the supplier and version
/// the caller read, and <see cref="PurchasePaymentFingerprint"/> of that read. Accounts, amount, journal and actor are
/// never taken from the caller.
/// </summary>
public sealed record PurchasePaymentPostingCommand(
    long CompanyId, long PaymentId, long SupplierId, int SourceVersion, string? Fingerprint);

public enum PurchasePaymentPostingOutcomeKind { Posted, Unchanged, Rejected, Fault }

/// <summary>
/// Committed (or, before the caller commits, pending) <c>ap_payment_source</c> row of a purchase payment.
/// <c>UnappliedAmount</c> is the value when read: equal to <c>Amount</c> on first posting, possibly lower on a later
/// replay after write-offs (006a4c).
/// </summary>
public sealed record PurchasePaymentPostingReceipt(
    long CompanyId, long PaymentId, long SupplierId, int SourceVersion, string Fingerprint, long SourceRowId,
    long JournalId, DateOnly BusinessDate, long BankAccountId, string BankReference, string BaseCurrency,
    decimal Amount, decimal UnappliedAmount);

/// <summary>
/// Posted/<c>Changed=true</c>: rows written in the caller's transaction. Unchanged: identical committed claim, nothing
/// written. Rejected: nothing written and the caller's transaction is still open. Fault: the caller's whole
/// transaction has been rolled back. <c>InvalidLine</c>: 1 unapplied-payment clearing, 2 fund account ledger.
/// </summary>
public sealed record PurchasePaymentPostingResult(
    PurchasePaymentPostingOutcomeKind Kind, bool Changed, int HttpStatus, string? ErrorCode = null,
    int? InvalidLine = null, PurchasePaymentPostingReceipt? Receipt = null);

/// <summary>Stable FI purchase payment posting error codes (front-end i18n keys).</summary>
public static class PurchasePaymentPostingErrors
{
    /// <summary>400: non-positive IDs/version or a non-canonical fingerprint.</summary>
    public const string InvalidInput = "FI.PURCHASE_PAYMENT_POSTING.INVALID_INPUT";
    /// <summary>404: missing document, another company, or a command for another company.</summary>
    public const string SourceNotFound = "FI.PURCHASE_PAYMENT_POSTING.SOURCE_NOT_FOUND";
    /// <summary>422: the saved document is not Approved (Draft, Pending, Rejected, deleted, or Posted without a source row).</summary>
    public const string SourceNotPostable = "FI.PURCHASE_PAYMENT_POSTING.SOURCE_NOT_POSTABLE";
    /// <summary>409: the command's supplier, version or fingerprint differs from the saved document (stale read).</summary>
    public const string SourceMismatch = "FI.PURCHASE_PAYMENT_POSTING.SOURCE_MISMATCH";
    /// <summary>409: FI already posted this payment with another supplier, version or fingerprint.</summary>
    public const string SourceConflict = "FI.PURCHASE_PAYMENT_POSTING.SOURCE_CONFLICT";
    /// <summary>422: the saved currency is not the current base currency or the saved content is unusable.</summary>
    public const string InvalidSource = "FI.PURCHASE_PAYMENT_POSTING.INVALID_SOURCE";
    /// <summary>409: another posted purchase payment already uses this reference for the same fund account.</summary>
    public const string BankReferenceDuplicate = "FI.PURCHASE_PAYMENT_POSTING.BANK_REFERENCE_DUPLICATE";
    /// <summary>422: the MD fund account is missing, inactive, in another currency or has no ledger account.</summary>
    public const string FundAccountInvalid = "FI.PURCHASE_PAYMENT_POSTING.FUND_ACCOUNT_INVALID";
    /// <summary>422: no usable <c>gl_purchase_payment_account_map</c> row for the company.</summary>
    public const string MappingMissing = "FI.PURCHASE_PAYMENT_POSTING.MAPPING_MISSING";
    /// <summary>422 with the journal line: an account is missing, inactive, not postable, or the ledger equals clearing.</summary>
    public const string AccountInvalid = "FI.PURCHASE_PAYMENT_POSTING.ACCOUNT_INVALID";
    /// <summary>409: another transaction holds the supplier, payment or bank-reference key; retry later.</summary>
    public const string LockTimeout = "FI.PURCHASE_PAYMENT_POSTING.LOCK_TIMEOUT";
    /// <summary>500: GL already holds the source key without an FI source row; transaction rolled back.</summary>
    public const string InconsistentState = "FI.PURCHASE_PAYMENT_POSTING.INCONSISTENT_STATE";
    /// <summary>500: writing the FI source row or the Posted status failed; transaction rolled back.</summary>
    public const string WriteFailed = "FI.PURCHASE_PAYMENT_POSTING.WRITE_FAILED";
}

/// <summary>
/// WU-FI-006a4b (ADR-252; BR-FI-166/167): posts one Approved purchase payment inside the caller's open SQL transaction on
/// the scoped DbContext. Lock order: supplier key → payment source key → FI replay check → document re-read under
/// UPDLOCK → bank-reference key and duplicate check → account map → MD fund account → GL joined posting
/// (Dr unapplied-payment clearing, Cr fund account ledger) → <c>ap_payment_source</c> with unapplied = amount and the
/// document marked Posted. Open AP is not changed (write-offs are 006a4c); the cash book leg is 010a2p. Calling without
/// an open transaction is a programming error (<see cref="InvalidOperationException"/>).
/// </summary>
public interface IPurchasePaymentPostingService
{
    Task<PurchasePaymentPostingResult> PostInCurrentTransactionAsync(PurchasePaymentPostingCommand? command,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Versioned canonical hash of the saved purchase payment fields the posting writes: company, document ID, supplier,
/// business date, currency, amount (4 decimals), fund account and bank reference. Status, number, remark, custom
/// fields and audit fields are excluded, so the approval transition does not change it. Length-prefixed.
/// Result: <c>FI-PURCHASE-PAYMENT-v1:</c> + 64 lowercase hex characters.
/// </summary>
public static class PurchasePaymentFingerprint
{
    public const string Prefix = "FI-PURCHASE-PAYMENT-v1:";

    public static string Create(PurchasePaymentDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var canonical = new StringBuilder(Prefix);
        Add(canonical, document.CompanyId.ToString(CultureInfo.InvariantCulture));
        Add(canonical, document.Id.ToString(CultureInfo.InvariantCulture));
        Add(canonical, document.SupplierId.ToString(CultureInfo.InvariantCulture));
        Add(canonical, document.BusinessDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        Add(canonical, document.Currency);
        Add(canonical, document.Amount.ToString("0.0000", CultureInfo.InvariantCulture));
        Add(canonical, document.BankAccountId.ToString(CultureInfo.InvariantCulture));
        Add(canonical, document.BankReference);
        return Prefix + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonical.ToString())));
    }

    private static void Add(StringBuilder builder, string value) =>
        builder.Append(value.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(value);
}

/// <summary>Pure checks of the purchase payment posting (no I/O).</summary>
public static class PurchasePaymentPostingRules
{
    public static bool IsWellFormed(PurchasePaymentPostingCommand? command) =>
        command is { CompanyId: > 0, PaymentId: > 0, SupplierId: > 0, SourceVersion: > 0 }
        && SalesInvoicePostingRules.IsCanonicalFingerprint(command.Fingerprint);

    /// <summary>Only a non-deleted Approved document may post (the approval workflow is the caller).</summary>
    public static bool IsPostable(PurchasePaymentDocument document) =>
        !document.IsDeleted && document.Status == PurchasePaymentDocumentStatus.Approved;

    /// <summary>Saved content usable for posting: positive money, canonical reference, base currency.</summary>
    public static bool IsUsable(PurchasePaymentDocument document, string? baseCurrency) =>
        document.BusinessDate != default
        && SalesInvoicePostingRules.IsMoney(document.Amount) && document.Amount > 0m
        && SalesInvoicePostingRules.IsCurrency(baseCurrency)
        && string.Equals(document.Currency, baseCurrency, StringComparison.Ordinal)
        && document.BankAccountId > 0 && document.SupplierId > 0
        && CollectionReceiptPostingRules.IsCanonicalBankReference(document.BankReference);
}
