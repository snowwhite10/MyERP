using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;

namespace MyERP.Modules.Finance.Application;

/// <summary>Client input: <see cref="Version"/> 0 means "not configured yet"; otherwise the saved map version.</summary>
public sealed record PurchasePaymentAccountMapInput(int Version, string? UnappliedPaymentAccountCode,
    string? PayableAccountCode);

/// <summary>
/// The company's purchase payment account map. <see cref="Configured"/> false (version 0, no accounts) is an explicit
/// "not set up" answer, not a 404: payments of this company cannot be posted until a map is saved.
/// <see cref="PurchaseInvoicePayableAccountCode"/> is the purchase invoice map's AP code (null when that map is not
/// configured); <see cref="Warnings"/> holds <see cref="PurchasePaymentAccountMapErrors.PayableDiffersFromPurchaseMap"/>
/// when a configured map names another AP control account (allowed, ADR-251).
/// </summary>
public sealed record PurchasePaymentAccountMapRead(bool Configured, int Version,
    SalesInvoiceMappedAccount? UnappliedPaymentAccount, SalesInvoiceMappedAccount? PayableAccount,
    string? PurchaseInvoicePayableAccountCode, IReadOnlyList<string> Warnings, DateTime? CreatedAt, long? CreatedBy,
    DateTime? UpdatedAt, long? UpdatedBy);

public sealed record PurchasePaymentAccountMapWriteResult(PurchasePaymentAccountMapRead Map, bool Changed);

public static class PurchasePaymentAccountMapErrors
{
    /// <summary>409: the request version is not the saved one (0 while a row exists, or a stale number).</summary>
    public const string VersionConflict = "FI.PAYMENT_MAP.VERSION_CONFLICT";
    /// <summary>422: a code is missing, inactive or not postable in MD, or both codes are equal; <c>accountErrors</c> names each field.</summary>
    public const string AccountInvalid = "FI.PAYMENT_MAP.ACCOUNT_INVALID";
    /// <summary><c>accountErrors</c> reason on the AP field when it equals the unapplied-payment code (trimmed, case-insensitive).</summary>
    public const string SameAccount = "FI.PAYMENT_MAP.SAME_ACCOUNT";
    /// <summary>Read warning: the AP control code differs from the purchase invoice map's payable code.</summary>
    public const string PayableDiffersFromPurchaseMap = "FI.PAYMENT_MAP.PAYABLE_DIFFERS_FROM_PURCHASE_MAP";
}

/// <summary>Pure maintenance rules (BR-FI-170); account postability reuses <see cref="SalesInvoiceAccountMapRules.AccountReason"/>.</summary>
public static class PurchasePaymentAccountMapRules
{
    public const string UnappliedPaymentField = "unappliedPaymentAccountCode";
    public const string PayableField = "payableAccountCode";

    /// <summary>Trims codes; blank, longer than MD's 30 characters or a negative version is a 400 naming every field.</summary>
    public static PurchasePaymentAccountMapInput Normalize(PurchasePaymentAccountMapInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (input.Version < 0) errors["version"] = ["Version must be 0 (not configured) or the saved version."];
        string Code(string field, string? value)
        {
            var code = value?.Trim() ?? "";
            if (code.Length == 0) errors[field] = ["Account code is required."];
            else if (code.Length > PurchasePaymentAccountMapping.CodeMaxLength)
                errors[field] = [$"Account code must not exceed {PurchasePaymentAccountMapping.CodeMaxLength} characters."];
            return code;
        }
        var normalized = new PurchasePaymentAccountMapInput(input.Version,
            Code(UnappliedPaymentField, input.UnappliedPaymentAccountCode), Code(PayableField, input.PayableAccountCode));
        if (errors.Count > 0) throw new RequestValidationException(errors);
        return normalized;
    }

    /// <summary>Same rule as SQL check <c>ck_gl_purchase_payment_account_map_distinct</c> (trimmed, case-insensitive).</summary>
    public static bool AccountsCollide(PurchasePaymentAccountMapInput input) => string.Equals(
        input.UnappliedPaymentAccountCode?.Trim(), input.PayableAccountCode?.Trim(), StringComparison.OrdinalIgnoreCase);

    public static bool SameAccounts(PurchasePaymentAccountMapping saved, PurchasePaymentAccountMapInput input) =>
        string.Equals(saved.UnappliedPaymentAccountCode, input.UnappliedPaymentAccountCode, StringComparison.Ordinal)
        && string.Equals(saved.PayableAccountCode, input.PayableAccountCode, StringComparison.Ordinal);

    /// <summary>True when the purchase invoice map exists and names another AP code (MD codes are case-insensitive).</summary>
    public static bool PayableDiffers(string paymentPayable, string? purchaseInvoicePayable) =>
        purchaseInvoicePayable is not null
        && !string.Equals(paymentPayable, purchaseInvoicePayable, StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// WU-FI-006a4d（ADR-254）：authorised read and create-or-update of the current company's purchase payment account map,
/// with the same contract as the collection map (ADR-123). The row version is the GL <c>FI/PurchasePayment</c> and
/// <c>FI/PaymentWriteOff</c> mapping version (ADR-251), so a save that changes no account returns changed=false and leaves
/// the version alone; a real change increments it and is audited as CREATE/UPDATE. Both codes must differ and be postable
/// in MD at save time (posting re-checks them). Concurrent creates lose on the unique company index, concurrent updates on
/// the version token; both with 409 <see cref="PurchasePaymentAccountMapErrors.VersionConflict"/>.
/// </summary>
public sealed class PurchasePaymentAccountMapService(MyErpDbContext db, ICurrentCompany company,
    ICurrentAuthorization authorization, IChartOfAccounts accounts)
{
    public const string ViewPermission = "GL.PAYMENT_MAP.VIEW";
    public const string EditPermission = "GL.PAYMENT_MAP.EDIT";
    private static readonly int[] DuplicateKeyErrors = [2601, 2627];

    public async Task<PurchasePaymentAccountMapRead> GetAsync(CancellationToken token)
    {
        var companyId = await FinanceAccess.RequireAsync(company, authorization, ViewPermission, token);
        var row = await db.Set<PurchasePaymentAccountMapping>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.CompanyId == companyId, token);
        return await ReadAsync(companyId, row, token);
    }

    public async Task<PurchasePaymentAccountMapWriteResult> SaveAsync(PurchasePaymentAccountMapInput request,
        CancellationToken token)
    {
        var companyId = await FinanceAccess.RequireAsync(company, authorization, EditPermission, token);
        var input = PurchasePaymentAccountMapRules.Normalize(request);
        var row = await db.Set<PurchasePaymentAccountMapping>().SingleOrDefaultAsync(x => x.CompanyId == companyId, token);
        if (!SalesInvoiceAccountMapRules.VersionMatches(input.Version, row?.Version ?? 0)) throw Conflict();
        if (row is not null && PurchasePaymentAccountMapRules.SameAccounts(row, input))
            return new(await ReadAsync(companyId, row, token), false);

        await RequireValidAsync(input, token);
        if (row is null)
        {
            row = new PurchasePaymentAccountMapping { CompanyId = companyId };
            db.Add(row);
        }
        row.UnappliedPaymentAccountCode = input.UnappliedPaymentAccountCode!;
        row.PayableAccountCode = input.PayableAccountCode!;
        try
        {
            await db.SaveChangesAsync(token);
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException
            || ex.InnerException is SqlException { Number: var n } && DuplicateKeyErrors.Contains(n))
        {
            db.ChangeTracker.Clear();
            throw Conflict();
        }
        return new(await ReadAsync(companyId, row, token), true);
    }

    /// <summary>MD reasons per field, plus <see cref="PurchasePaymentAccountMapErrors.SameAccount"/> on the AP field.</summary>
    private async Task RequireValidAsync(PurchasePaymentAccountMapInput input, CancellationToken token)
    {
        var reasons = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (field, code) in new[]
                 {
                     (PurchasePaymentAccountMapRules.UnappliedPaymentField, input.UnappliedPaymentAccountCode!),
                     (PurchasePaymentAccountMapRules.PayableField, input.PayableAccountCode!)
                 })
        {
            var reason = SalesInvoiceAccountMapRules.AccountReason(await accounts.FindAsync(code, token));
            if (reason is not null) reasons[field] = reason;
        }
        if (PurchasePaymentAccountMapRules.AccountsCollide(input))
            reasons.TryAdd(PurchasePaymentAccountMapRules.PayableField, PurchasePaymentAccountMapErrors.SameAccount);
        if (reasons.Count > 0)
            throw new BusinessRuleException(PurchasePaymentAccountMapErrors.AccountInvalid,
                "Both mapped accounts must exist, be active, have no child accounts and differ from each other.")
            {
                Extensions = new Dictionary<string, object?>(StringComparer.Ordinal) { ["accountErrors"] = reasons }
            };
    }

    private async Task<PurchasePaymentAccountMapRead> ReadAsync(long companyId, PurchasePaymentAccountMapping? row,
        CancellationToken token)
    {
        var purchasePayable = await db.Set<PurchaseInvoiceAccountMapping>().AsNoTracking()
            .Where(x => x.CompanyId == companyId).Select(x => x.PayableAccountCode).SingleOrDefaultAsync(token);
        if (row is null) return new(false, 0, null, null, purchasePayable, [], null, null, null, null);

        async Task<SalesInvoiceMappedAccount> Label(string code)
        {
            var account = await accounts.FindAsync(code, token);
            return new(code, account?.Name, account?.IsActive ?? false, account?.IsPostable ?? false);
        }
        string[] warnings = PurchasePaymentAccountMapRules.PayableDiffers(row.PayableAccountCode, purchasePayable)
            ? [PurchasePaymentAccountMapErrors.PayableDiffersFromPurchaseMap]
            : [];
        return new(true, row.Version, await Label(row.UnappliedPaymentAccountCode), await Label(row.PayableAccountCode),
            purchasePayable, warnings, row.CreatedAt, row.CreatedBy, row.UpdatedAt, row.UpdatedBy);
    }

    private static ConflictException Conflict() => new(PurchasePaymentAccountMapErrors.VersionConflict,
        "The purchase payment account map has been changed by another user. Please reload.");
}
