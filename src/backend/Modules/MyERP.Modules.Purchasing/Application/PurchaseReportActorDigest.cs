using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using MyERP.Shared.Security;

namespace MyERP.Modules.Purchasing.Application;

/// <summary>Binding for the current actor's effective PUR report authority.</summary>
public static class PurchaseReportActorDigest
{
    public static string Compute(UserCompanyAuthorization authorization)
    {
        ArgumentNullException.ThrowIfNull(authorization);
        if (authorization.UserId <= 0 || authorization.CompanyId <= 0)
            throw new ArgumentException("A signed-in company actor is required.", nameof(authorization));
        static string Number(long? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "";
        var scope = authorization.FilterFor(PurchasingPermissions.ReportView)
            ?? throw new ArgumentException("PUR report permission is required.", nameof(authorization));
        var canonical = string.Join('|', "v1", Number(authorization.UserId), Number(authorization.CompanyId),
            authorization.IsFullAccess ? "1" : "0", scope.EffectiveScope.ToString(),
            Number(scope.BranchId), Number(scope.DepartmentId),
            string.Join(',', authorization.RoleIds.OrderBy(x => x)),
            string.Join(',', authorization.Permissions.OrderBy(x => x.Key, StringComparer.Ordinal)
                .Select(x => x.Key + ":" + x.Value)));
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(
            "MyERP.PUR.ReportActor.v1\n" + canonical)));
    }
}
