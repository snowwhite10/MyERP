using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using MyERP.Modules.Finance.Domain;
using MyERP.Shared.Errors;
using MyERP.Shared.Security;

namespace MyERP.Modules.Finance.Application;

/// <summary>A page and totals of one saved FI customer or supplier statement capture.</summary>
public sealed record FiStatementPage(long ManifestId, DateOnly From, DateOnly Through,
    string BaseCurrency, DateTimeOffset CapturedAt, DateTimeOffset ExpiresAt,
    decimal Opening, decimal Charges, decimal Credits, decimal Allocations, decimal Closing,
    int TotalLines, int Page, int PageSize, IReadOnlyList<FiStatementLine> Lines);

/// <summary>Shared authorisation, validation and paging of the customer and supplier statement owners (ADR-260).</summary>
internal static class FiStatementOwnerSupport
{
    public const int FirstPageSize = 50;

    public static async Task<UserCompanyAuthorization> RequireActorAsync(ICurrentCompany company,
        ICurrentAuthorization authorization, string permission, string deniedMessage, CancellationToken token)
    {
        var actor = await authorization.GetAsync(token);
        if (company.CompanyId is not > 0 || actor?.CompanyId != company.CompanyId
            || actor.UserId <= 0 || actor.FilterFor(permission) is null
            || actor.FilterFor(permission)!.EffectiveScope != DataScope.Company)
            throw new ForbiddenException("COMMON.PERMISSION.DENIED", deniedMessage);
        return actor;
    }

    public static void Validate(string partnerField, string partnerLabel, long partnerId,
        DateOnly from, DateOnly through)
    {
        if (partnerId <= 0) throw new RequestValidationException(partnerField, $"{partnerLabel} is required.");
        if (from == default)
            throw new RequestValidationException("from", "Statement start date is required.");
        if (through == default || through < from || through.DayNumber - from.DayNumber >= 366)
            throw new RequestValidationException("through", "Statement range must contain 1 to 366 days.");
    }

    public static void ValidatePage(long manifestId, int page, int pageSize)
    {
        if (manifestId <= 0)
            throw new RequestValidationException("manifestId", "Statement manifest is required.");
        if (page < 1)
            throw new RequestValidationException("page", "Page must be positive.");
        if (pageSize is < 1 or > 200)
            throw new RequestValidationException("pageSize", "Page size must be between 1 and 200.");
    }

    public static string RequireBaseCurrency(string? currency) =>
        currency is null || currency.Length != 3 || currency.Any(c => c is < 'A' or > 'Z')
            ? throw new ConflictException("FI.STATEMENT.BASE_CURRENCY_INVALID", "Company base currency is unavailable.")
            : currency;

    public static FiStatementPage Page(FiStatementManifestRecord record,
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

    /// <summary>Binds a capture to the actor's current grant; the domain prefix keeps AR and AP digests distinct.</summary>
    public static string ActorDigest(UserCompanyAuthorization actor, string permission, string domain)
    {
        var scope = actor.FilterFor(permission)!;
        var canonical = string.Join('|', "v1", actor.UserId.ToString(CultureInfo.InvariantCulture),
            actor.CompanyId.ToString(CultureInfo.InvariantCulture), actor.IsFullAccess ? "1" : "0",
            scope.EffectiveScope.ToString(), actor.BranchId?.ToString(CultureInfo.InvariantCulture) ?? "",
            actor.DepartmentId?.ToString(CultureInfo.InvariantCulture) ?? "",
            string.Join(',', actor.RoleIds.OrderBy(x => x)),
            string.Join(',', actor.Permissions.OrderBy(x => x.Key, StringComparer.Ordinal)
                .Select(x => x.Key + ":" + x.Value)));
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(domain + "\n" + canonical)));
    }
}
