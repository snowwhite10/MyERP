using Microsoft.EntityFrameworkCore;
using MyERP.Modules.System.Domain;
using MyERP.Shared.Approvals;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Time;

namespace MyERP.Modules.System.Application.Approvals;

/// <summary>
/// 審批事件的站內通知（REQ_F4117.30.4、ADR-305）。只把通知加入同一 DbContext，由呼叫端的 SaveChanges 與交易一起提交，
/// 審批動作回滾時通知也不存在。來源鍵 <c>SYS.APPROVAL:{實例}:STEP:{步驟}</c>／<c>:APPROVED</c>／<c>:REJECTED</c>
/// 在重試時不變；同一收件人同一來源鍵已存在時略過。
/// </summary>
/// <remarks>
/// 標題是訊息代碼 <c>approval.{pending|approved|rejected}:{單據類型}</c>，由收件箱翻譯成用戶的語言；
/// 內文是單號、摘要及駁回意見（資料本身，不需翻譯）。目標路徑：審批人開啟審批待辦，送審人開啟單據模組提供的單據頁。
/// </remarks>
internal sealed class ApprovalNotifier(MyErpDbContext db, IClock clock, IEnumerable<IApprovalResultHandler> resultHandlers)
{
    public const string Category = "approval";
    public const string TasksPath = "/sys/approvals";
    private const int MaxBody = 2000;

    /// <summary>目前步驟成為待處理時，通知可處理的用戶（本人、角色成員及今天有效的代理人；送審人只在允許自審時包含）。</summary>
    public async Task StepPendingAsync(ApprovalInstance instance, ApprovalInstanceStep step, CancellationToken token)
    {
        var approvers = await ApproverIdsAsync(instance.CompanyId, step, token);
        var recipients = await WithDelegatesAsync(instance.CompanyId, approvers, token);
        if (!instance.AllowSelfApproval) recipients.Remove(instance.SubmittedBy);
        await AddAsync(instance, recipients, $"SYS.APPROVAL:{instance.Id}:STEP:{step.StepNo}",
            $"approval.pending:{instance.DocumentType}", Body(instance, null), TasksPath, token);
    }

    /// <summary>最終核准或駁回時通知送審人；送審人本人作出決定（允許自審）時不通知。</summary>
    public async Task CompletedAsync(ApprovalInstance instance, long actedBy, string? comment, CancellationToken token)
    {
        if (instance.SubmittedBy == actedBy || instance.Status is not (ApprovalStatus.Approved or ApprovalStatus.Rejected)) return;
        var activeSubmitter = await ActiveMembersAsync(instance.CompanyId, [instance.SubmittedBy], token);
        var evt = instance.Status == ApprovalStatus.Approved ? "approved" : "rejected";
        var path = resultHandlers.FirstOrDefault(h => string.Equals(h.DocumentType, instance.DocumentType, StringComparison.Ordinal))
            ?.DocumentPath(instance.DocumentId);
        await AddAsync(instance, activeSubmitter, $"SYS.APPROVAL:{instance.Id}:{evt.ToUpperInvariant()}",
            $"approval.{evt}:{instance.DocumentType}", Body(instance, instance.Status == ApprovalStatus.Rejected ? comment : null),
            IsSafePath(path) ? path : null, token);
    }

    private async Task AddAsync(ApprovalInstance instance, HashSet<long> recipients, string sourceKey, string title, string body,
        string? targetPath, CancellationToken token)
    {
        if (recipients.Count == 0) return;
        var ids = recipients.ToArray();
        var existing = await db.Set<SystemNotification>().AsNoTracking()
            .Where(n => n.CompanyId == instance.CompanyId && n.SourceKey == sourceKey && ids.Contains(n.RecipientUserId))
            .Select(n => n.RecipientUserId).ToListAsync(token);
        var expiresAt = clock.LocalNow.AddDays(90);
        foreach (var recipient in ids.Except(existing).Order())
        {
            db.Set<SystemNotification>().Add(new SystemNotification
            {
                CompanyId = instance.CompanyId,
                RecipientUserId = recipient,
                Category = Category,
                Title = title,
                Body = body,
                TargetPath = targetPath,
                SourceKey = sourceKey,
                ExpiresAt = expiresAt,
            });
        }
    }

    internal static string Body(ApprovalInstance instance, string? comment)
    {
        var text = string.IsNullOrEmpty(instance.Summary) ? instance.DocumentNo : $"{instance.DocumentNo} · {instance.Summary}";
        if (!string.IsNullOrEmpty(comment)) text += "\n" + comment;
        return text.Length > MaxBody ? text[..MaxBody] : text;
    }

    /// <summary>與 <c>NotificationPublisher</c> 相同的站內路徑規則；不符時不帶連結。</summary>
    internal static bool IsSafePath(string? path) =>
        path is { Length: > 0 and <= 500 } && path.StartsWith('/') && !path.StartsWith("//", StringComparison.Ordinal) && !path.Contains('\\');

    private async Task<HashSet<long>> ApproverIdsAsync(long companyId, ApprovalInstanceStep step, CancellationToken token)
    {
        if (step.ApproverType == ApproverType.User)
            return step.UserId is { } userId ? await ActiveMembersAsync(companyId, [userId], token) : [];
        var holders = await db.Set<SystemUserRole>().AsNoTracking()
            .Where(ur => ur.CompanyId == companyId && ur.RoleId == step.RoleId
                && db.Set<SystemRole>().Any(r => r.Id == ur.RoleId && r.IsActive))
            .Select(ur => ur.UserId).ToListAsync(token);
        return await ActiveMembersAsync(companyId, holders, token);
    }

    /// <summary>加入今天（業務日期）有效的代理人：被代理人是審批人，代理人也須是本公司啟用用戶。</summary>
    private async Task<HashSet<long>> WithDelegatesAsync(long companyId, HashSet<long> approvers, CancellationToken token)
    {
        if (approvers.Count == 0) return approvers;
        var today = clock.Today;
        var ids = approvers.ToArray();
        var delegates = await db.Set<ApprovalDelegation>().AsNoTracking()
            .Where(d => d.CompanyId == companyId && ids.Contains(d.DelegatorUserId) && d.IsActive && d.StartDate <= today && d.EndDate >= today)
            .Select(d => d.DelegateUserId).ToListAsync(token);
        approvers.UnionWith(await ActiveMembersAsync(companyId, delegates, token));
        return approvers;
    }

    private async Task<HashSet<long>> ActiveMembersAsync(long companyId, IEnumerable<long> userIds, CancellationToken token)
    {
        var ids = userIds.Distinct().ToArray();
        if (ids.Length == 0) return [];
        var members = await db.Set<SystemUserCompany>().AsNoTracking()
            .Where(uc => ids.Contains(uc.UserId) && uc.CompanyId == companyId && uc.IsActive
                && db.Set<SystemUser>().Any(u => u.Id == uc.UserId && u.IsActive))
            .Select(uc => uc.UserId).ToListAsync(token);
        return [.. members];
    }
}
