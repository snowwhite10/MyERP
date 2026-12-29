using Microsoft.EntityFrameworkCore;
using MyERP.Modules.System.Application.Approvals;
using MyERP.Modules.System.Domain;
using MyERP.Shared.Approvals;
using MyERP.Shared.Errors;

namespace MyERP.IntegrationTests.Database;

/// <summary>SYS-NOTIFY-008～010：審批事件發布站內通知（REQ_F4117.30.4）。</summary>
public sealed partial class ApprovalWorkflowTests
{
    [Fact]
    public async Task ApprovalEventsNotifyTheCurrentApproversAndTheSubmitter()
    {
        var org = await CreateOrgAsync();
        // 送審人也有主管角色（不允許自審，不通知）；Stranger 在另一間公司有同一角色（不通知）
        await AddRoleAsync(org.CompanyId, org.Submitter, org.SupervisorRole);
        await CreateFlowAsync(org.CompanyId, "TST.NOTIFY",
            new ApprovalStepInput("Supervisor", ApproverType.Role, org.SupervisorRole, null, null),
            new ApprovalStepInput("Manager", ApproverType.User, null, org.Manager, null));
        var handler = new PathHandler("TST.NOTIFY", id => $"/tst/notify/{id}/edit");
        await using var db = Context(org.CompanyId);
        // 經理今天請假，代理人 Outsider 也收到第二步通知
        await new ApprovalDelegationService(db).CreateAsync(
            new ApprovalDelegationInput(org.Manager, org.Outsider, new DateOnly(2026, 10, 11), new DateOnly(2026, 10, 11), null), Ct);

        var submitted = await Engine(db, org.Submitter, handler).SubmitAsync(new ApprovalSubmission("TST.NOTIFY", 5, "N-1", 10m, "Office chairs"), Ct);
        var stepOne = Assert.Single(await NotificationsAsync(org.CompanyId));
        Assert.Equal((org.Supervisor, "approval", "approval.pending:TST.NOTIFY", "N-1 · Office chairs", "/sys/approvals", $"SYS.APPROVAL:{submitted.InstanceId}:STEP:1"),
            (stepOne.RecipientUserId, stepOne.Category, stepOne.Title, stepOne.Body, stepOne.TargetPath, stepOne.SourceKey));
        Assert.Null(stepOne.ReadAt);
        Assert.Equal(Clock.LocalNow.AddDays(90), stepOne.ExpiresAt);

        var advanced = await Engine(db, org.Supervisor, handler).ApproveAsync(submitted.InstanceId, new ApprovalDecision(null, 1), Ct);
        var stepTwo = (await NotificationsAsync(org.CompanyId)).Where(n => n.SourceKey.EndsWith(":STEP:2", StringComparison.Ordinal)).ToList();
        Assert.Equal([org.Manager, org.Outsider], stepTwo.Select(n => n.RecipientUserId).Order());
        Assert.DoesNotContain(await NotificationsAsync(org.CompanyId), n => n.RecipientUserId == org.Submitter);

        await Engine(db, org.Manager, handler).RejectAsync(submitted.InstanceId, new ApprovalDecision(" Too expensive ", advanced.Version), Ct);
        var rejected = Assert.Single(await NotificationsAsync(org.CompanyId), n => n.RecipientUserId == org.Submitter);
        Assert.Equal(("approval.rejected:TST.NOTIFY", "N-1 · Office chairs\nToo expensive", "/tst/notify/5/edit", $"SYS.APPROVAL:{submitted.InstanceId}:REJECTED"),
            (rejected.Title, rejected.Body, rejected.TargetPath, rejected.SourceKey));

        // 駁回後再送審：新實例有新的來源鍵；全部核准後通知送審人
        var again = await Engine(db, org.Submitter, handler).SubmitAsync(new ApprovalSubmission("TST.NOTIFY", 5, "N-1", 10m), Ct);
        var first = await Engine(db, org.Supervisor, handler).ApproveAsync(again.InstanceId, new ApprovalDecision(null, 1), Ct);
        await Engine(db, org.Outsider, handler).ApproveAsync(again.InstanceId, new ApprovalDecision(null, first.Version), Ct);
        var all = await NotificationsAsync(org.CompanyId);
        Assert.Equal(2, all.Count(n => n.RecipientUserId == org.Supervisor));
        var approved = Assert.Single(all, n => n.SourceKey == $"SYS.APPROVAL:{again.InstanceId}:APPROVED");
        Assert.Equal((org.Submitter, "approval.approved:TST.NOTIFY", "N-1", "/tst/notify/5/edit"),
            (approved.RecipientUserId, approved.Title, approved.Body, approved.TargetPath));
        Assert.Equal(8, all.Count);
        Assert.DoesNotContain(all, n => n.RecipientUserId == org.Stranger || n.RecipientUserId == org.Gm);
    }

    [Fact]
    public async Task ImmediateApprovalsCancellationsAndSelfDecisionsPublishNothingExtra()
    {
        var org = await CreateOrgAsync();
        await AddRoleAsync(org.CompanyId, org.Submitter, org.SupervisorRole);
        await CreateFlowAsync(org.CompanyId, "TST.SELF", [new ApprovalStepInput("Supervisor", ApproverType.Role, org.SupervisorRole, null, null)], allowSelfApproval: true);
        await CreateFlowAsync(org.CompanyId, "TST.UNSAFE", new ApprovalStepInput("Manager", ApproverType.User, null, org.Manager, null));
        await using var db = Context(org.CompanyId);

        // 沒有流程：立即核准，不通知
        Assert.Equal(ApprovalStatus.Approved, (await Engine(db, org.Submitter).SubmitAsync(new ApprovalSubmission("TST.NOFLOW", 1, "X-1", 1m), Ct)).Status);
        Assert.Empty(await NotificationsAsync(org.CompanyId));

        // 允許自審：送審人也是審批人並收到待辦通知；自己核准時不再通知自己
        var self = await Engine(db, org.Submitter).SubmitAsync(new ApprovalSubmission("TST.SELF", 1, "S-1", 1m), Ct);
        Assert.Equal([org.Submitter, org.Supervisor], (await NotificationsAsync(org.CompanyId)).Select(n => n.RecipientUserId).Order());
        await Engine(db, org.Submitter).ApproveAsync(self.InstanceId, new ApprovalDecision(null, 1), Ct);
        Assert.Equal(2, (await NotificationsAsync(org.CompanyId)).Count);

        // 撤回不通知；單據模組回傳非站內路徑時通知不帶連結
        var unsafePath = new PathHandler("TST.UNSAFE", _ => "//elsewhere.example/doc");
        var pending = await Engine(db, org.Submitter, unsafePath).SubmitAsync(new ApprovalSubmission("TST.UNSAFE", 1, "U-1", 1m), Ct);
        await Engine(db, org.Submitter).CancelAsync("TST.UNSAFE", 1, Ct);
        Assert.Equal(3, (await NotificationsAsync(org.CompanyId)).Count);
        var resubmitted = await Engine(db, org.Submitter, unsafePath).SubmitAsync(new ApprovalSubmission("TST.UNSAFE", 1, "U-1", 1m), Ct);
        Assert.NotEqual(pending.InstanceId, resubmitted.InstanceId);
        await Engine(db, org.Manager, unsafePath).ApproveAsync(resubmitted.InstanceId, new ApprovalDecision(null, 1), Ct);
        var result = Assert.Single(await NotificationsAsync(org.CompanyId), n => n.RecipientUserId == org.Submitter && n.Title.StartsWith("approval.approved", StringComparison.Ordinal));
        Assert.Null(result.TargetPath);

        // 停用的審批人不收通知
        await using (var admin = Context(null))
        {
            (await admin.Set<SystemUser>().SingleAsync(u => u.Id == org.Manager, Ct)).IsActive = false;
            await admin.SaveChangesAsync(Ct);
        }

        var inactive = await Engine(db, org.Submitter).SubmitAsync(new ApprovalSubmission("TST.UNSAFE", 2, "U-2", 1m), Ct);
        Assert.DoesNotContain(await NotificationsAsync(org.CompanyId), n => n.SourceKey == $"SYS.APPROVAL:{inactive.InstanceId}:STEP:1");
    }

    [Fact]
    public async Task NotificationsRollBackWithTheApprovalActionAndRetriesDoNotDuplicate()
    {
        var org = await CreateOrgAsync();
        await CreateFlowAsync(org.CompanyId, "TST.NOTIFYTX", new ApprovalStepInput("Manager", ApproverType.User, null, org.Manager, null));

        // 呼叫端交易回滾：實例與通知都不存在
        await using (var caller = Context(org.CompanyId))
        {
            await using var transaction = await caller.Database.BeginTransactionAsync(Ct);
            await Engine(caller, org.Submitter).SubmitAsync(new ApprovalSubmission("TST.NOTIFYTX", 1, "T-1", 1m), Ct);
            Assert.Single(await caller.Set<SystemNotification>().AsNoTracking().Where(n => n.CompanyId == org.CompanyId).ToListAsync(Ct));
            await transaction.RollbackAsync(Ct);
        }

        Assert.Empty(await NotificationsAsync(org.CompanyId));

        await using var db = Context(org.CompanyId);
        var submitted = await Engine(db, org.Submitter).SubmitAsync(new ApprovalSubmission("TST.NOTIFYTX", 1, "T-1", 1m), Ct);

        // 單據模組處理失敗：審批與送審人通知一併回滾
        await using (var failing = Context(org.CompanyId))
        {
            await Assert.ThrowsAsync<BusinessRuleException>(() =>
                Engine(failing, org.Manager, new FailingHandler(failing, "TST.NOTIFYTX")).ApproveAsync(submitted.InstanceId, new ApprovalDecision(null, 1), Ct));
        }

        Assert.DoesNotContain(await NotificationsAsync(org.CompanyId), n => n.RecipientUserId == org.Submitter);

        // 重試同一事件（同一來源鍵）不新增通知
        await using (var retry = Context(org.CompanyId))
        {
            var instance = await retry.Set<ApprovalInstance>().Include(x => x.Steps).SingleAsync(x => x.Id == submitted.InstanceId, Ct);
            var notifier = new ApprovalNotifier(retry, Clock, []);
            await notifier.StepPendingAsync(instance, instance.Steps.Single(), Ct);
            await retry.SaveChangesAsync(Ct);
        }

        Assert.Single(await NotificationsAsync(org.CompanyId));

        // 內文：單號、摘要、駁回意見，超過 2000 字截斷；目標路徑只接受站內路徑
        var body = ApprovalNotifier.Body(new ApprovalInstance { DocumentType = "X.Y", DocumentNo = "D-1", Summary = new string('s', 1990) }, "Reason");
        Assert.Equal(2000, body.Length);
        Assert.StartsWith("D-1 · sss", body, StringComparison.Ordinal);
        Assert.True(ApprovalNotifier.IsSafePath("/pur/requisitions/1/edit"));
        foreach (var path in new[] { null, "", "//host/x", "https://host/x", "/a\\b", "/" + new string('p', 500) })
            Assert.False(ApprovalNotifier.IsSafePath(path));
    }

    private async Task<List<SystemNotification>> NotificationsAsync(long companyId)
    {
        await using var db = Context(companyId);
        return await db.Set<SystemNotification>().AsNoTracking().Where(n => n.CompanyId == companyId).OrderBy(n => n.Id).ToListAsync(Ct);
    }

    private sealed class PathHandler(string documentType, Func<long, string?> path) : IApprovalResultHandler
    {
        public string DocumentType => documentType;

        public Task HandleAsync(ApprovalCompleted result, CancellationToken cancellationToken) => Task.CompletedTask;

        public string? DocumentPath(long documentId) => path(documentId);
    }
}
