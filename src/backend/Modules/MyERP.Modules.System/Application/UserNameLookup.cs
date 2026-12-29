using MyERP.Modules.System.Contracts;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.Modules.System.Application;

/// <summary>
/// <see cref="IUserNameLookup"/> 實作：沿用審批歷史的同一批次查詢（含已停用／已刪除用戶），每次呼叫最多一次查詢；
/// 必須在公司上下文內呼叫，與呼叫端單據的公司隔離一致。
/// </summary>
public sealed class UserNameLookup(MyErpDbContext db) : IUserNameLookup
{
    public async Task<IReadOnlyDictionary<long, string>> UsernamesAsync(IReadOnlyCollection<long> userIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(userIds);
        _ = db.CurrentCompanyId
            ?? throw new ForbiddenException(SystemQueries.CompanyUnavailable, "An active company context is required.");
        return await SystemQueries.UsernamesAsync(db, userIds.Where(x => x > 0), cancellationToken);
    }
}
