using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;

namespace MyERP.Modules.Finance.Application;

/// <summary>Client input for one category: <see cref="Version"/> 0 means "not configured yet"; otherwise the saved row version.</summary>
public sealed record OtherCollectionAccountMapInput(int Version, string? IncomeAccountCode);

/// <summary>MD income account of a mapping row with its current label; <see cref="IsUsable"/> is the posting rule (active, leaf, Revenue).</summary>
public sealed record OtherCollectionMappedAccount(long Id, string? Code, string? Name, bool IsActive, bool IsPostable,
    bool IsUsable);

/// <summary>
/// One MD income category and its FI income account. <see cref="Configured"/> false (version 0, no account) is an explicit
/// "not set up" row: other collections of this category cannot be posted (422 FI.OTHER_COLLECTION_POSTING.MAPPING_MISSING).
/// </summary>
public sealed record OtherCollectionAccountMapRow(long IncomeCategoryId, string? IncomeCategoryCode,
    string? IncomeCategoryName, bool IncomeCategoryActive, bool Configured, int Version,
    OtherCollectionMappedAccount? IncomeAccount, DateTime? CreatedAt, long? CreatedBy, DateTime? UpdatedAt, long? UpdatedBy);

public sealed record OtherCollectionAccountMapList(IReadOnlyList<OtherCollectionAccountMapRow> Items);

public sealed record OtherCollectionAccountMapWriteResult(OtherCollectionAccountMapRow Row, bool Changed);

public static class OtherCollectionAccountMapErrors
{
    /// <summary>409: the request version is not the saved row version (0 while a row exists, or a stale number).</summary>
    public const string VersionConflict = "FI.OTHER_COLLECTION_MAP.VERSION_CONFLICT";
    /// <summary>404: the category does not exist in the current company (deleted, other company or unknown id).</summary>
    public const string CategoryNotFound = "FI.OTHER_COLLECTION_MAP.CATEGORY_NOT_FOUND";
    /// <summary>422: the category is an expense category; only income categories are mapped.</summary>
    public const string CategoryInvalid = "FI.OTHER_COLLECTION_MAP.CATEGORY_INVALID";
    /// <summary>422: the account cannot be credited by an other collection; <c>reason</c> names why.</summary>
    public const string AccountInvalid = "FI.OTHER_COLLECTION_MAP.ACCOUNT_INVALID";
    /// <summary><c>reason</c> when the account is an asset/liability/equity/cost/expense account (AR control, unapplied clearing, bank…).</summary>
    public const string NotRevenueAccount = "FI.OTHER_COLLECTION_MAP.NOT_REVENUE_ACCOUNT";
}

/// <summary>Pure maintenance rules (BR-FI-052); the account type rule is the posting rule <see cref="OtherCollectionPostingRules.IsIncomeAccount"/>.</summary>
public static class OtherCollectionAccountMapRules
{
    public const string AccountField = "incomeAccountCode";
    public const int CodeMaxLength = 30;

    /// <summary>Trims the code; blank, longer than MD's 30 characters or a negative version is a 400 naming every field.</summary>
    public static OtherCollectionAccountMapInput Normalize(OtherCollectionAccountMapInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (input.Version < 0) errors["version"] = ["Version must be 0 (not configured) or the saved version."];
        var code = input.IncomeAccountCode?.Trim() ?? "";
        if (code.Length == 0) errors[AccountField] = ["Account code is required."];
        else if (code.Length > CodeMaxLength)
            errors[AccountField] = [$"Account code must not exceed {CodeMaxLength} characters."];
        if (errors.Count > 0) throw new RequestValidationException(errors);
        return input with { IncomeAccountCode = code };
    }

    /// <summary>MD reason first (missing, inactive, has children), then the Revenue type rule; null when usable.</summary>
    public static string? AccountReason(AccountInfo? account) =>
        SalesInvoiceAccountMapRules.AccountReason(account)
        ?? (OtherCollectionPostingRules.IsIncomeAccount(account) ? null : OtherCollectionAccountMapErrors.NotRevenueAccount);
}

/// <summary>
/// WU-FI-007b2b（REQ_F4116.2.7、BR-FI-052）：authorised maintenance of <c>gl_other_collection_account_map</c>. The list has
/// one row per MD income category of the current company (inactive included, expense excluded, ordered by code);
/// unconfigured categories are version 0. A save creates (version 0) or updates (saved version) one category's row; the row
/// version is the GL <c>FI/OtherCollection</c> mapping version (ADR-258), so a save naming the same account returns
/// changed=false and keeps the version. Posted other collections keep the account and version they were posted with.
/// Concurrent creates lose on the unique company+category index, concurrent updates on the version token; both 409.
/// </summary>
public sealed class OtherCollectionAccountMapService(MyErpDbContext db, ICurrentCompany company,
    ICurrentAuthorization authorization, IChartOfAccounts accounts, IIncomeExpenseCategoryLookup categories)
{
    public const string ViewPermission = "GL.OTHER_COLLECTION_MAP.VIEW";
    public const string EditPermission = "GL.OTHER_COLLECTION_MAP.EDIT";
    private static readonly int[] DuplicateKeyErrors = [2601, 2627];

    public async Task<OtherCollectionAccountMapList> ListAsync(CancellationToken token)
    {
        var companyId = await FinanceAccess.RequireAsync(company, authorization, ViewPermission, token);
        var incomeCategories = await categories.ListAsync(IncomeExpenseDirection.Income, token);
        var rows = await db.Set<OtherCollectionAccountMapping>().AsNoTracking().Where(x => x.CompanyId == companyId)
            .ToDictionaryAsync(x => x.IncomeCategoryId, token);
        var items = new List<OtherCollectionAccountMapRow>(incomeCategories.Count);
        foreach (var category in incomeCategories)
            items.Add(await ToRowAsync(category.Id, category.Code, category.Name, category.IsActive,
                rows.GetValueOrDefault(category.Id), token));
        return new(items);
    }

    public async Task<OtherCollectionAccountMapWriteResult> SaveAsync(long incomeCategoryId,
        OtherCollectionAccountMapInput request, CancellationToken token)
    {
        var companyId = await FinanceAccess.RequireAsync(company, authorization, EditPermission, token);
        var input = OtherCollectionAccountMapRules.Normalize(request);
        var category = await categories.FindByIdAsync(incomeCategoryId, token)
            ?? throw new NotFoundException(OtherCollectionAccountMapErrors.CategoryNotFound, "Income category",
                incomeCategoryId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (category.Direction != IncomeExpenseDirection.Income)
            throw new BusinessRuleException(OtherCollectionAccountMapErrors.CategoryInvalid,
                "Only income categories can be mapped to an other collection income account.");

        var row = await db.Set<OtherCollectionAccountMapping>()
            .SingleOrDefaultAsync(x => x.CompanyId == companyId && x.IncomeCategoryId == incomeCategoryId, token);
        if (input.Version != (row?.Version ?? 0)) throw Conflict();
        var account = await accounts.FindAsync(input.IncomeAccountCode!, token);
        var reason = OtherCollectionAccountMapRules.AccountReason(account);
        if (reason is not null)
            throw new BusinessRuleException(OtherCollectionAccountMapErrors.AccountInvalid,
                "The account must exist, be active, have no child accounts and be a revenue account.")
            {
                Extensions = new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["reason"] = reason, ["field"] = OtherCollectionAccountMapRules.AccountField
                }
            };
        if (row is not null && row.IncomeAccountId == account!.Id)
            return new(await ToRowAsync(incomeCategoryId, category.Code, category.Name, category.IsActive, row, token),
                false);

        if (row is null)
        {
            row = new OtherCollectionAccountMapping { CompanyId = companyId, IncomeCategoryId = incomeCategoryId };
            db.Add(row);
        }
        row.IncomeAccountId = account!.Id;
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
        return new(await ToRowAsync(incomeCategoryId, category.Code, category.Name, category.IsActive, row, token), true);
    }

    private async Task<OtherCollectionAccountMapRow> ToRowAsync(long categoryId, string code, string name, bool active,
        OtherCollectionAccountMapping? row, CancellationToken token)
    {
        if (row is null) return new(categoryId, code, name, active, false, 0, null, null, null, null, null);
        var account = await accounts.FindByIdAsync(row.IncomeAccountId, token);
        var mapped = new OtherCollectionMappedAccount(row.IncomeAccountId, account?.Code, account?.Name,
            account?.IsActive ?? false, account?.IsPostable ?? false,
            OtherCollectionAccountMapRules.AccountReason(account) is null);
        return new(categoryId, code, name, active, true, row.Version, mapped, row.CreatedAt, row.CreatedBy, row.UpdatedAt,
            row.UpdatedBy);
    }

    private static ConflictException Conflict() => new(OtherCollectionAccountMapErrors.VersionConflict,
        "The other collection account map has been changed by another user. Please reload.");
}
