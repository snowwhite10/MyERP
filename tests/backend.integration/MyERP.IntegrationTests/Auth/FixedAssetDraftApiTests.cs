using System.Globalization;
using System.Data.Common;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.TestHost;
using MyERP.IntegrationTests.Database;
using MyERP.Modules.Finance.Application;
using MyERP.Modules.MasterData.Application;
using MyERP.Modules.System.Application;
using MyERP.Modules.System.Application.Auth;
using MyERP.Modules.System.Application.Authorization;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;

namespace MyERP.IntegrationTests.Auth;

public sealed class FixedAssetDraftApiTests(TestDatabase database) : IAsyncLifetime
{
    private const string Path = "/api/v1/fa/assets";
    private const string Password = "Strong pass 2026!";
    private ApiFactory factory = null!;
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() { factory = new ApiFactory(database); return ValueTask.CompletedTask; }
    public async ValueTask DisposeAsync() => await factory.DisposeAsync();

    [Fact]
    public async Task FI_FA_CAP_HTTP_ZeroStepWithoutMapRollsBackAssetAndSysRound()
    {
        var company = await CreateCompanyAsync();
        var assetClass = await CreateClassAsync(company);
        var role = await CreateRoleAsync(FixedAssetDraftService.CreatePermission,
            FixedAssetDraftService.ViewPermission, FixedAssetSubmissionService.SubmitPermission);
        var (userId, token) = await CreateUserAsync();
        await AssignAsync(userId, company, role);
        using var client = factory.CreateClient();
        using var created = await SendAsync(client, HttpMethod.Post, Path, token, company,
            new { assetCode = "FA" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(),
                description = "Machine", assetClassId = assetClass, acquisitionDate = "2026-12-01",
                inServiceDate = "2026-12-01", cost = 1000m, residual = 100m,
                usefulLifeMonths = 12, sourceReference = "PO-1" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var draft = await ReadAsync(created);
        var id = draft.GetProperty("id").GetInt64();
        var version = draft.GetProperty("version").GetInt32();
        var before = await CountsAsync(company);

        using var refused = await SendAsync(client, HttpMethod.Post, $"{Path}/{id}/submit", token, company,
            new { version });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.StatusCode);
        Assert.Equal(FixedAssetApprovalPosting.MappingMissing,
            (await AssertTraceAsync(refused)).GetProperty("errorCode").GetString());
        using var reread = await SendAsync(client, HttpMethod.Get, $"{Path}/{id}", token, company);
        Assert.Equal(HttpStatusCode.OK, reread.StatusCode);
        var saved = await ReadAsync(reread);
        Assert.Equal(0, saved.GetProperty("status").GetInt32());
        Assert.Equal(version, saved.GetProperty("version").GetInt32());
        Assert.Equal(before, await CountsAsync(company));
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MyErpDbContext>();
        Assert.Equal(0, await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS [Value] FROM dbo.sys_approval_instance WHERE document_type = 'FA.ASSET' AND document_id = {0}",
            id).SingleAsync(Ct));
    }

    [Fact]
    public async Task FI_FA_CAP_HTTP_ZeroStepPostsOneBalancedJournalAndPermanentSource()
    {
        var company = await CreateCompanyAsync();
        var assetClass = await CreateClassAsync(company);
        var (assetAccount, clearingAccount) = await CreateMappingAccountsAsync(company);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MyErpDbContext>();
            await db.Database.ExecuteSqlRawAsync(
                "INSERT dbo.fa_asset_account_map (company_id, asset_class_id, asset_account_id, clearing_account_id, created_at, created_by, version) VALUES ({0},{1},{2},{3},SYSUTCDATETIME(),1,1)",
                [company, assetClass, assetAccount, clearingAccount], Ct);
            await db.Database.ExecuteSqlRawAsync(
                "INSERT dbo.gl_period (company_id,start_date,end_date,status,created_at,created_by,version) VALUES ({0},'2026-12-01','2026-12-31','Open',SYSUTCDATETIME(),1,1)",
                [company], Ct);
        }
        var role = await CreateRoleAsync(FixedAssetDraftService.CreatePermission,
            FixedAssetDraftService.ViewPermission, FixedAssetSubmissionService.SubmitPermission);
        var (userId, token) = await CreateUserAsync();
        await AssignAsync(userId, company, role);
        using var client = factory.CreateClient();
        using var created = await SendAsync(client, HttpMethod.Post, Path, token, company,
            new { assetCode = "FA" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(),
                description = "Machine", assetClassId = assetClass, acquisitionDate = "2026-12-01",
                inServiceDate = "2026-12-01", cost = 1000m, residual = 100m,
                usefulLifeMonths = 12, sourceReference = "PO-1" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var draft = await ReadAsync(created);
        var id = draft.GetProperty("id").GetInt64();
        var version = draft.GetProperty("version").GetInt32();
        using var submitted = await SendAsync(client, HttpMethod.Post, $"{Path}/{id}/submit", token, company,
            new { version });
        Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
        var result = await ReadAsync(submitted);
        Assert.Equal(4, result.GetProperty("status").GetInt32());
        var journalId = result.GetProperty("posting").GetProperty("journalId").GetInt64();
        Assert.True(journalId > 0);
        await using var verifyScope = factory.Services.CreateAsyncScope();
        var verify = verifyScope.ServiceProvider.GetRequiredService<MyErpDbContext>();
        Assert.Equal(1, await verify.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS [Value] FROM dbo.fa_acquisition_source WHERE company_id = {0} AND asset_id = {1} AND gl_journal_id = {2}",
            company, id, journalId).SingleAsync(Ct));
        Assert.Equal(2, await verify.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS [Value] FROM dbo.gl_journal_line WHERE company_id = {0} AND journal_id = {1}",
            company, journalId).SingleAsync(Ct));
        using var replay = await SendAsync(client, HttpMethod.Post, $"{Path}/{id}/submit", token, company,
            new { version });
        Assert.Equal(HttpStatusCode.Conflict, replay.StatusCode);
    }

    [Fact]
    public async Task FI_FA_CAP_HTTP_TwoStepWithdrawResubmitAndFinalApprovalPostExactlyOnce()
    {
        var company = await CreateCompanyAsync();
        var assetClass = await CreateClassAsync(company);
        var (assetAccount, clearingAccount) = await CreateMappingAccountsAsync(company);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MyErpDbContext>();
            await db.Database.ExecuteSqlRawAsync(
                "INSERT dbo.fa_asset_account_map (company_id, asset_class_id, asset_account_id, clearing_account_id, created_at, created_by, version) VALUES ({0},{1},{2},{3},SYSUTCDATETIME(),1,1)",
                [company, assetClass, assetAccount, clearingAccount], Ct);
            await db.Database.ExecuteSqlRawAsync(
                "INSERT dbo.gl_period (company_id,start_date,end_date,status,created_at,created_by,version) VALUES ({0},'2026-12-01','2026-12-31','Open',SYSUTCDATETIME(),1,1)",
                [company], Ct);
        }
        var submitRole = await CreateRoleAsync(FixedAssetDraftService.CreatePermission,
            FixedAssetDraftService.ViewPermission, FixedAssetSubmissionService.SubmitPermission);
        var flowRole = await CreateRoleAsync(SystemPermissions.ApprovalFlowCreate);
        var approveRole = await CreateRoleAsync(SystemPermissions.ApprovalProcess, SystemPermissions.ApprovalView);
        var (submitterId, submitter) = await CreateUserAsync();
        var (flowOwnerId, flowOwner) = await CreateUserAsync();
        var (approverId, approver) = await CreateUserAsync();
        await AssignAsync(submitterId, company, submitRole);
        await AssignAsync(flowOwnerId, company, flowRole);
        await AssignAsync(approverId, company, approveRole);
        using var client = factory.CreateClient();
        using var flow = await SendAsync(client, HttpMethod.Post, "/api/v1/sys/approval-flows", flowOwner, company,
            new { documentType = "FA.ASSET", name = "Asset approval", allowSelfApproval = false,
                steps = new object[]
                {
                    new { name = "First", approverType = "User", userId = approverId },
                    new { name = "Final", approverType = "User", userId = approverId }
                } });
        Assert.Equal(HttpStatusCode.Created, flow.StatusCode);

        using var created = await SendAsync(client, HttpMethod.Post, Path, submitter, company,
            new { assetCode = "FA" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(),
                description = "Machine", assetClassId = assetClass, acquisitionDate = "2026-12-01",
                inServiceDate = "2026-12-01", cost = 1000m, residual = 100m,
                usefulLifeMonths = 12, sourceReference = "PO-1" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var draft = await ReadAsync(created);
        var id = draft.GetProperty("id").GetInt64();
        var version = draft.GetProperty("version").GetInt32();
        var before = await CountsAsync(company);

        using var firstSubmit = await SendAsync(client, HttpMethod.Post, $"{Path}/{id}/submit", submitter, company,
            new { version });
        Assert.Equal(HttpStatusCode.OK, firstSubmit.StatusCode);
        var pending = await ReadAsync(firstSubmit);
        Assert.Equal(1, pending.GetProperty("status").GetInt32());
        var oldInstance = pending.GetProperty("approval").GetProperty("instanceId").GetInt64();
        Assert.Equal(before.Gl, (await CountsAsync(company)).Gl);

        using var withdrawn = await SendAsync(client, HttpMethod.Post, $"{Path}/{id}/withdraw", submitter, company,
            new { version = pending.GetProperty("version").GetInt32() });
        Assert.Equal(HttpStatusCode.OK, withdrawn.StatusCode);
        var withdrawnState = await ReadAsync(withdrawn);
        Assert.Equal(0, withdrawnState.GetProperty("status").GetInt32());
        Assert.Equal("Cancelled", withdrawnState.GetProperty("approval").GetProperty("status").GetString());
        using var staleDecision = await SendAsync(client, HttpMethod.Post,
            $"/api/v1/sys/approvals/{oldInstance}/approve", approver, company, new { version = 1 });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, staleDecision.StatusCode);
        Assert.Equal(before.Gl, (await CountsAsync(company)).Gl);

        using var resubmitted = await SendAsync(client, HttpMethod.Post, $"{Path}/{id}/submit", submitter, company,
            new { version = withdrawnState.GetProperty("version").GetInt32() });
        Assert.Equal(HttpStatusCode.OK, resubmitted.StatusCode);
        var secondRound = await ReadAsync(resubmitted);
        var instance = secondRound.GetProperty("approval").GetProperty("instanceId").GetInt64();
        Assert.NotEqual(oldInstance, instance);
        using var firstDecision = await SendAsync(client, HttpMethod.Post,
            $"/api/v1/sys/approvals/{instance}/approve", approver, company, new { version = 1 });
        Assert.Equal(HttpStatusCode.OK, firstDecision.StatusCode);
        var afterFirst = await ReadAsync(firstDecision);
        Assert.Equal("Pending", afterFirst.GetProperty("status").GetString());
        Assert.Equal(2, afterFirst.GetProperty("currentStepNo").GetInt32());
        Assert.Equal(before.Gl, (await CountsAsync(company)).Gl);

        using var finalDecision = await SendAsync(client, HttpMethod.Post,
            $"/api/v1/sys/approvals/{instance}/approve", approver, company, new { version = 2 });
        Assert.Equal(HttpStatusCode.OK, finalDecision.StatusCode);
        Assert.Equal("Approved", (await ReadAsync(finalDecision)).GetProperty("status").GetString());
        using var reread = await SendAsync(client, HttpMethod.Get, $"{Path}/{id}", submitter, company);
        Assert.Equal(4, (await ReadAsync(reread)).GetProperty("status").GetInt32());
        await using var verifyScope = factory.Services.CreateAsyncScope();
        var verify = verifyScope.ServiceProvider.GetRequiredService<MyErpDbContext>();
        Assert.Equal(1, await verify.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS [Value] FROM dbo.fa_acquisition_source WHERE company_id = {0} AND asset_id = {1}",
            company, id).SingleAsync(Ct));
        Assert.Equal(2, await verify.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS [Value] FROM dbo.gl_journal_line WHERE company_id = {0} AND journal_id = (SELECT gl_journal_id FROM dbo.fa_acquisition_source WHERE company_id = {0} AND asset_id = {1})",
            company, id).SingleAsync(Ct));
        Assert.Equal(before.Gl + 1, (await CountsAsync(company)).Gl);
        using var replay = await SendAsync(client, HttpMethod.Post,
            $"/api/v1/sys/approvals/{instance}/approve", approver, company, new { version = 2 });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, replay.StatusCode);
        Assert.Equal(before.Gl + 1, (await CountsAsync(company)).Gl);

        using var secondCreated = await SendAsync(client, HttpMethod.Post, Path, submitter, company,
            new { assetCode = "FA" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(),
                description = "Rejected machine", assetClassId = assetClass, acquisitionDate = "2026-12-01",
                inServiceDate = "2026-12-01", cost = 500m, residual = 50m,
                usefulLifeMonths = 12, sourceReference = "PO-2" });
        Assert.Equal(HttpStatusCode.Created, secondCreated.StatusCode);
        var secondDraft = await ReadAsync(secondCreated);
        var secondId = secondDraft.GetProperty("id").GetInt64();
        using var secondSubmitted = await SendAsync(client, HttpMethod.Post, $"{Path}/{secondId}/submit", submitter,
            company, new { version = secondDraft.GetProperty("version").GetInt32() });
        Assert.Equal(HttpStatusCode.OK, secondSubmitted.StatusCode);
        var secondPending = await ReadAsync(secondSubmitted);
        var rejectedInstance = secondPending.GetProperty("approval").GetProperty("instanceId").GetInt64();
        using var rejected = await SendAsync(client, HttpMethod.Post,
            $"/api/v1/sys/approvals/{rejectedInstance}/reject", approver, company,
            new { version = 1, comment = "Not approved" });
        Assert.Equal(HttpStatusCode.OK, rejected.StatusCode);
        Assert.Equal("Rejected", (await ReadAsync(rejected)).GetProperty("status").GetString());
        using var rejectedCard = await SendAsync(client, HttpMethod.Get, $"{Path}/{secondId}", submitter, company);
        Assert.Equal(2, (await ReadAsync(rejectedCard)).GetProperty("status").GetInt32());
        Assert.Equal(before.Gl + 1, (await CountsAsync(company)).Gl);
        Assert.Equal(0, await verify.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS [Value] FROM dbo.fa_acquisition_source WHERE company_id = {0} AND asset_id = {1}",
            company, secondId).SingleAsync(Ct));
    }

    [Fact]
    public async Task FI_FA_CAP_HTTP_FinalDecisionWithInactiveClassRollsBackSysAndCanRetry()
    {
        var company = await CreateCompanyAsync();
        var assetClass = await CreateClassAsync(company);
        var (assetAccount, clearingAccount) = await CreateMappingAccountsAsync(company);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MyErpDbContext>();
            await db.Database.ExecuteSqlRawAsync(
                "INSERT dbo.fa_asset_account_map (company_id, asset_class_id, asset_account_id, clearing_account_id, created_at, created_by, version) VALUES ({0},{1},{2},{3},SYSUTCDATETIME(),1,1)",
                [company, assetClass, assetAccount, clearingAccount], Ct);
            await db.Database.ExecuteSqlRawAsync(
                "INSERT dbo.gl_period (company_id,start_date,end_date,status,created_at,created_by,version) VALUES ({0},'2026-12-01','2026-12-31','Open',SYSUTCDATETIME(),1,1)",
                [company], Ct);
        }
        var submitRole = await CreateRoleAsync(FixedAssetDraftService.CreatePermission,
            FixedAssetDraftService.ViewPermission, FixedAssetSubmissionService.SubmitPermission);
        var flowRole = await CreateRoleAsync(SystemPermissions.ApprovalFlowCreate);
        var approveRole = await CreateRoleAsync(SystemPermissions.ApprovalProcess, SystemPermissions.ApprovalView);
        var (submitterId, submitter) = await CreateUserAsync();
        var (flowOwnerId, flowOwner) = await CreateUserAsync();
        var (approverId, approver) = await CreateUserAsync();
        await AssignAsync(submitterId, company, submitRole);
        await AssignAsync(flowOwnerId, company, flowRole);
        await AssignAsync(approverId, company, approveRole);
        using var client = factory.CreateClient();
        using var flow = await SendAsync(client, HttpMethod.Post, "/api/v1/sys/approval-flows", flowOwner, company,
            new { documentType = "FA.ASSET", name = "Asset approval", allowSelfApproval = false,
                steps = new object[] { new { name = "Final", approverType = "User", userId = approverId } } });
        Assert.Equal(HttpStatusCode.Created, flow.StatusCode);
        using var created = await SendAsync(client, HttpMethod.Post, Path, submitter, company,
            new { assetCode = "FA" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(),
                description = "Machine", assetClassId = assetClass, acquisitionDate = "2026-12-01",
                inServiceDate = "2026-12-01", cost = 1000m, residual = 100m,
                usefulLifeMonths = 12, sourceReference = "PO-1" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var draft = await ReadAsync(created);
        var id = draft.GetProperty("id").GetInt64();
        using var submitted = await SendAsync(client, HttpMethod.Post, $"{Path}/{id}/submit", submitter, company,
            new { version = draft.GetProperty("version").GetInt32() });
        Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
        var pending = await ReadAsync(submitted);
        var instance = pending.GetProperty("approval").GetProperty("instanceId").GetInt64();
        var before = await CountsAsync(company);

        await SetClassStateAsync(assetClass, false, false);
        using var failed = await SendAsync(client, HttpMethod.Post,
            $"/api/v1/sys/approvals/{instance}/approve", approver, company, new { version = 1 });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, failed.StatusCode);
        Assert.Equal(FixedAssetApprovalPosting.ClassInvalid,
            (await AssertTraceAsync(failed)).GetProperty("errorCode").GetString());
        using var saved = await SendAsync(client, HttpMethod.Get, $"{Path}/{id}", submitter, company);
        Assert.Equal(1, (await ReadAsync(saved)).GetProperty("status").GetInt32());
        using var decision = await SendAsync(client, HttpMethod.Get,
            $"/api/v1/sys/approvals/{instance}", approver, company);
        var savedDecision = await ReadAsync(decision);
        Assert.Equal("Pending", savedDecision.GetProperty("status").GetString());
        Assert.Equal(1, savedDecision.GetProperty("version").GetInt32());
        Assert.Equal(before, await CountsAsync(company));
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MyErpDbContext>();
            Assert.Equal(0, await db.Database.SqlQueryRaw<int>(
                "SELECT COUNT(*) AS [Value] FROM dbo.fa_acquisition_source WHERE company_id = {0} AND asset_id = {1}",
                company, id).SingleAsync(Ct));
        }

        await SetClassStateAsync(assetClass, true, false);
        using var retried = await SendAsync(client, HttpMethod.Post,
            $"/api/v1/sys/approvals/{instance}/approve", approver, company, new { version = 1 });
        Assert.Equal(HttpStatusCode.OK, retried.StatusCode);
        Assert.Equal("Approved", (await ReadAsync(retried)).GetProperty("status").GetString());
        Assert.Equal(before.Gl + 1, (await CountsAsync(company)).Gl);
    }

    [Fact]
    public async Task FI_FA_CAP_HTTP_FinalDecisionWithClosedPeriodRollsBackSysAndCanRetry()
    {
        var company = await CreateCompanyAsync();
        var assetClass = await CreateClassAsync(company);
        var (assetAccount, clearingAccount) = await CreateMappingAccountsAsync(company);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MyErpDbContext>();
            await db.Database.ExecuteSqlRawAsync(
                "INSERT dbo.fa_asset_account_map (company_id, asset_class_id, asset_account_id, clearing_account_id, created_at, created_by, version) VALUES ({0},{1},{2},{3},SYSUTCDATETIME(),1,1)",
                [company, assetClass, assetAccount, clearingAccount], Ct);
            await db.Database.ExecuteSqlRawAsync(
                "INSERT dbo.gl_period (company_id,start_date,end_date,status,created_at,created_by,version) VALUES ({0},'2026-12-01','2026-12-31','Open',SYSUTCDATETIME(),1,1)",
                [company], Ct);
        }
        var submitRole = await CreateRoleAsync(FixedAssetDraftService.CreatePermission,
            FixedAssetDraftService.ViewPermission, FixedAssetSubmissionService.SubmitPermission);
        var flowRole = await CreateRoleAsync(SystemPermissions.ApprovalFlowCreate);
        var approveRole = await CreateRoleAsync(SystemPermissions.ApprovalProcess, SystemPermissions.ApprovalView);
        var (submitterId, submitter) = await CreateUserAsync();
        var (flowOwnerId, flowOwner) = await CreateUserAsync();
        var (approverId, approver) = await CreateUserAsync();
        await AssignAsync(submitterId, company, submitRole);
        await AssignAsync(flowOwnerId, company, flowRole);
        await AssignAsync(approverId, company, approveRole);
        using var client = factory.CreateClient();
        using var flow = await SendAsync(client, HttpMethod.Post, "/api/v1/sys/approval-flows", flowOwner, company,
            new { documentType = "FA.ASSET", name = "Asset period approval", allowSelfApproval = false,
                steps = new object[] { new { name = "Final", approverType = "User", userId = approverId } } });
        Assert.Equal(HttpStatusCode.Created, flow.StatusCode);
        using var created = await SendAsync(client, HttpMethod.Post, Path, submitter, company,
            new { assetCode = "FA" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(),
                description = "Period machine", assetClassId = assetClass, acquisitionDate = "2026-12-01",
                inServiceDate = "2026-12-01", cost = 1000m, residual = 100m,
                usefulLifeMonths = 12, sourceReference = "PO-PERIOD" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var draft = await ReadAsync(created);
        var id = draft.GetProperty("id").GetInt64();
        using var submitted = await SendAsync(client, HttpMethod.Post, $"{Path}/{id}/submit", submitter, company,
            new { version = draft.GetProperty("version").GetInt32() });
        Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
        var pending = await ReadAsync(submitted);
        var instance = pending.GetProperty("approval").GetProperty("instanceId").GetInt64();
        var pendingVersion = pending.GetProperty("version").GetInt32();
        var before = await CountsAsync(company);

        await SetPeriodStateAsync(company, "Closed");
        var route = $"/api/v1/sys/approvals/{instance}/approve";
        using var failed = await SendAsync(client, HttpMethod.Post, route, approver, company, new { version = 1 });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, failed.StatusCode);
        Assert.Equal(GlPostingErrors.PeriodClosed,
            (await AssertTraceAsync(failed)).GetProperty("errorCode").GetString());
        using var cardResponse = await SendAsync(client, HttpMethod.Get, $"{Path}/{id}", submitter, company);
        var card = await ReadAsync(cardResponse);
        Assert.Equal(1, card.GetProperty("status").GetInt32());
        Assert.Equal(pendingVersion, card.GetProperty("version").GetInt32());
        using var approvalResponse = await SendAsync(client, HttpMethod.Get,
            $"/api/v1/sys/approvals/{instance}", approver, company);
        var approval = await ReadAsync(approvalResponse);
        Assert.Equal("Pending", approval.GetProperty("status").GetString());
        Assert.Equal(1, approval.GetProperty("version").GetInt32());
        Assert.Equal(before, await CountsAsync(company));
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MyErpDbContext>();
            Assert.Equal(0, await db.Database.SqlQueryRaw<int>(
                "SELECT COUNT(*) AS [Value] FROM dbo.fa_acquisition_source WHERE company_id = {0} AND asset_id = {1}",
                company, id).SingleAsync(Ct));
        }

        await SetPeriodStateAsync(company, "Open");
        using var retried = await SendAsync(client, HttpMethod.Post, route, approver, company, new { version = 1 });
        Assert.Equal(HttpStatusCode.OK, retried.StatusCode);
        Assert.Equal("Approved", (await ReadAsync(retried)).GetProperty("status").GetString());
        Assert.Equal(before.Gl + 1, (await CountsAsync(company)).Gl);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MyErpDbContext>();
            Assert.Equal(1, await db.Database.SqlQueryRaw<int>(
                "SELECT COUNT(*) AS [Value] FROM dbo.fa_acquisition_source WHERE company_id = {0} AND asset_id = {1}",
                company, id).SingleAsync(Ct));
            Assert.Equal(2, await db.Database.SqlQueryRaw<int>(
                "SELECT COUNT(*) AS [Value] FROM dbo.gl_journal_line WHERE company_id = {0} AND journal_id = (SELECT gl_journal_id FROM dbo.fa_acquisition_source WHERE company_id = {0} AND asset_id = {1})",
                company, id).SingleAsync(Ct));
        }
    }

    [Fact]
    public async Task FI_FA_CAP_HTTP_ConcurrentFinalDecisionsCreateOneSourceAndOneBalancedJournal()
    {
        var company = await CreateCompanyAsync();
        var assetClass = await CreateClassAsync(company);
        var (assetAccount, clearingAccount) = await CreateMappingAccountsAsync(company);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MyErpDbContext>();
            await db.Database.ExecuteSqlRawAsync(
                "INSERT dbo.fa_asset_account_map (company_id, asset_class_id, asset_account_id, clearing_account_id, created_at, created_by, version) VALUES ({0},{1},{2},{3},SYSUTCDATETIME(),1,1)",
                [company, assetClass, assetAccount, clearingAccount], Ct);
            await db.Database.ExecuteSqlRawAsync(
                "INSERT dbo.gl_period (company_id,start_date,end_date,status,created_at,created_by,version) VALUES ({0},'2026-12-01','2026-12-31','Open',SYSUTCDATETIME(),1,1)",
                [company], Ct);
        }
        var submitRole = await CreateRoleAsync(FixedAssetDraftService.CreatePermission,
            FixedAssetDraftService.ViewPermission, FixedAssetSubmissionService.SubmitPermission);
        var flowRole = await CreateRoleAsync(SystemPermissions.ApprovalFlowCreate);
        var approveRole = await CreateRoleAsync(SystemPermissions.ApprovalProcess, SystemPermissions.ApprovalView);
        var (submitterId, submitter) = await CreateUserAsync();
        var (flowOwnerId, flowOwner) = await CreateUserAsync();
        var (approverId, approver) = await CreateUserAsync();
        await AssignAsync(submitterId, company, submitRole);
        await AssignAsync(flowOwnerId, company, flowRole);
        await AssignAsync(approverId, company, approveRole);
        using var setupClient = factory.CreateClient();
        using var flow = await SendAsync(setupClient, HttpMethod.Post, "/api/v1/sys/approval-flows", flowOwner, company,
            new { documentType = "FA.ASSET", name = "Concurrent final approval", allowSelfApproval = false,
                steps = new object[] { new { name = "Final", approverType = "User", userId = approverId } } });
        Assert.Equal(HttpStatusCode.Created, flow.StatusCode);
        using var created = await SendAsync(setupClient, HttpMethod.Post, Path, submitter, company,
            new { assetCode = "FA" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(),
                description = "Concurrent machine", assetClassId = assetClass, acquisitionDate = "2026-12-01",
                inServiceDate = "2026-12-01", cost = 1000m, residual = 100m,
                usefulLifeMonths = 12, sourceReference = "PO-CONCURRENT" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var draft = await ReadAsync(created);
        var id = draft.GetProperty("id").GetInt64();
        using var submitted = await SendAsync(setupClient, HttpMethod.Post, $"{Path}/{id}/submit", submitter,
            company, new { version = draft.GetProperty("version").GetInt32() });
        Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
        var instance = (await ReadAsync(submitted)).GetProperty("approval").GetProperty("instanceId").GetInt64();
        var before = await CountsAsync(company);

        using var firstClient = factory.CreateClient();
        using var secondClient = factory.CreateClient();
        var route = $"/api/v1/sys/approvals/{instance}/approve";
        var firstTask = SendAsync(firstClient, HttpMethod.Post, route, approver, company, new { version = 1 });
        var secondTask = SendAsync(secondClient, HttpMethod.Post, route, approver, company, new { version = 1 });
        using var first = await firstTask;
        using var second = await secondTask;
        var responses = new[] { first, second };
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        var loser = Assert.Single(responses, response => response.StatusCode != HttpStatusCode.OK);
        Assert.True(loser.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.UnprocessableEntity,
            $"Unexpected losing status: {loser.StatusCode}");
        var losingError = await AssertTraceAsync(loser);
        Assert.Equal(loser.StatusCode == HttpStatusCode.Conflict
                ? "FI.ASSET.APPROVAL_STATE_CHANGED" : "SYS.APPROVAL.NOT_PENDING",
            losingError.GetProperty("errorCode").GetString());

        using var cardResponse = await SendAsync(setupClient, HttpMethod.Get, $"{Path}/{id}", submitter, company);
        Assert.Equal(HttpStatusCode.OK, cardResponse.StatusCode);
        var card = await ReadAsync(cardResponse);
        Assert.Equal(4, card.GetProperty("status").GetInt32());
        using var approvalResponse = await SendAsync(setupClient, HttpMethod.Get,
            $"/api/v1/sys/approvals/{instance}", approver, company);
        Assert.Equal(HttpStatusCode.OK, approvalResponse.StatusCode);
        var approval = await ReadAsync(approvalResponse);
        Assert.Equal("Approved", approval.GetProperty("status").GetString());
        Assert.Equal(2, approval.GetProperty("version").GetInt32());

        await using var verifyScope = factory.Services.CreateAsyncScope();
        var verify = verifyScope.ServiceProvider.GetRequiredService<MyErpDbContext>();
        Assert.Equal(1, await verify.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS [Value] FROM dbo.fa_acquisition_source WHERE company_id = {0} AND asset_id = {1}",
            company, id).SingleAsync(Ct));
        Assert.Equal(1, await verify.Database.SqlQueryRaw<int>(
            "SELECT COUNT(DISTINCT gl_journal_id) AS [Value] FROM dbo.fa_acquisition_source WHERE company_id = {0} AND asset_id = {1}",
            company, id).SingleAsync(Ct));
        Assert.Equal(2, await verify.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS [Value] FROM dbo.gl_journal_line WHERE company_id = {0} AND journal_id = (SELECT gl_journal_id FROM dbo.fa_acquisition_source WHERE company_id = {0} AND asset_id = {1})",
            company, id).SingleAsync(Ct));
        Assert.Equal(1000m, await verify.Database.SqlQueryRaw<decimal>(
            "SELECT SUM(debit) AS [Value] FROM dbo.gl_journal_line WHERE company_id = {0} AND journal_id = (SELECT gl_journal_id FROM dbo.fa_acquisition_source WHERE company_id = {0} AND asset_id = {1}) AND account_id = {2}",
            company, id, assetAccount).SingleAsync(Ct));
        Assert.Equal(1000m, await verify.Database.SqlQueryRaw<decimal>(
            "SELECT SUM(credit) AS [Value] FROM dbo.gl_journal_line WHERE company_id = {0} AND journal_id = (SELECT gl_journal_id FROM dbo.fa_acquisition_source WHERE company_id = {0} AND asset_id = {1}) AND account_id = {2}",
            company, id, clearingAccount).SingleAsync(Ct));
        var after = await CountsAsync(company);
        Assert.Equal(before.Asset, after.Asset);
        Assert.Equal(before.Gl + 1, after.Gl);
        Assert.True(after.Audit > before.Audit);
        using var replay = await SendAsync(setupClient, HttpMethod.Post, route, approver, company,
            new { version = 1 });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, replay.StatusCode);
        Assert.Equal(after, await CountsAsync(company));
    }

    [Fact]
    public async Task FI_FA_MAP_HTTP_CreateNoopAndStaleVersionKeepGlUnchanged()
    {
        var company = await CreateCompanyAsync();
        var assetClass = await CreateClassAsync(company);
        var (assetAccount, clearingAccount) = await CreateMappingAccountsAsync(company);
        var role = await CreateRoleAsync(FixedAssetAccountMapService.ViewPermission,
            FixedAssetAccountMapService.EditPermission);
        var (userId, token) = await CreateUserAsync();
        await AssignAsync(userId, company, role);
        using var client = factory.CreateClient();
        var path = "/api/v1/fa/asset-account-maps/" + assetClass;
        var glBefore = (await CountsAsync(company)).Gl;

        using var empty = await SendAsync(client, HttpMethod.Get, path, token, company);
        Assert.Equal(HttpStatusCode.OK, empty.StatusCode);
        var unconfigured = await ReadAsync(empty);
        Assert.False(unconfigured.GetProperty("configured").GetBoolean());
        Assert.Equal(0, unconfigured.GetProperty("version").GetInt32());

        var input = new { version = 0, assetAccountId = assetAccount, clearingAccountId = clearingAccount };
        using var created = await SendAsync(client, HttpMethod.Put, path, token, company, input);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var saved = await ReadAsync(created);
        Assert.True(saved.GetProperty("configured").GetBoolean());
        Assert.Equal(assetAccount, saved.GetProperty("assetAccountId").GetInt64());
        Assert.Equal(clearingAccount, saved.GetProperty("clearingAccountId").GetInt64());
        var version = saved.GetProperty("version").GetInt32();
        Assert.True(version > 0);

        using var same = await SendAsync(client, HttpMethod.Put, path, token, company,
            new { version, assetAccountId = assetAccount, clearingAccountId = clearingAccount });
        Assert.Equal(HttpStatusCode.OK, same.StatusCode);
        Assert.Equal(version, (await ReadAsync(same)).GetProperty("version").GetInt32());

        using var stale = await SendAsync(client, HttpMethod.Put, path, token, company, input);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal(FixedAssetAccountMapService.VersionConflict,
            (await AssertTraceAsync(stale)).GetProperty("errorCode").GetString());
        using var reloaded = await SendAsync(client, HttpMethod.Get, path, token, company);
        Assert.Equal(HttpStatusCode.OK, reloaded.StatusCode);
        Assert.Equal(version, (await ReadAsync(reloaded)).GetProperty("version").GetInt32());
        Assert.Equal(glBefore, (await CountsAsync(company)).Gl);
    }

    [Fact]
    public async Task FI_FA_MAP_HTTP_PermissionClassAndAccountRejectionsLeaveMapAndGlUntouched()
    {
        var company = await CreateCompanyAsync();
        var foreignCompany = await CreateCompanyAsync();
        var assetClass = await CreateClassAsync(company);
        var foreignClass = await CreateClassAsync(foreignCompany);
        var (assetAccount, clearingAccount) = await CreateMappingAccountsAsync(company);
        var (foreignAccount, _) = await CreateMappingAccountsAsync(foreignCompany);
        var viewRole = await CreateRoleAsync(FixedAssetAccountMapService.ViewPermission);
        var editRole = await CreateRoleAsync(FixedAssetAccountMapService.EditPermission);
        var (viewerId, viewer) = await CreateUserAsync();
        var (editorId, editor) = await CreateUserAsync();
        await AssignAsync(viewerId, company, viewRole);
        await AssignAsync(editorId, company, editRole);
        using var client = factory.CreateClient();
        var path = "/api/v1/fa/asset-account-maps/" + assetClass;
        var input = new { version = 0, assetAccountId = assetAccount, clearingAccountId = clearingAccount };
        var before = await CountsAsync(company);

        Assert.Equal(HttpStatusCode.Unauthorized,
            (await SendAsync(client, HttpMethod.Get, path, null, company)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await SendAsync(client, HttpMethod.Put, path, viewer, company, input)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await SendAsync(client, HttpMethod.Get, path, editor, company)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await SendAsync(client, HttpMethod.Get, path, viewer, foreignCompany)).StatusCode);

        using var hidden = await SendAsync(client, HttpMethod.Put,
            "/api/v1/fa/asset-account-maps/" + foreignClass, editor, company, input);
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        Assert.Equal("FI.ASSET_MAP.CLASS_NOT_FOUND", (await AssertTraceAsync(hidden)).GetProperty("errorCode").GetString());

        await SetClassStateAsync(assetClass, false, false);
        using var inactiveClass = await SendAsync(client, HttpMethod.Put, path, editor, company, input);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, inactiveClass.StatusCode);
        Assert.Equal("FI.ASSET_MAP.CLASS_INACTIVE",
            (await AssertTraceAsync(inactiveClass)).GetProperty("errorCode").GetString());
        await SetClassStateAsync(assetClass, true, false);

        foreach (var (accountId, reason) in new[]
        {
            (foreignAccount, "AssetAccountMissing"),
            (assetAccount + 999999, "AssetAccountMissing")
        })
        {
            using var rejected = await SendAsync(client, HttpMethod.Put, path, editor, company,
                new { version = 0, assetAccountId = accountId, clearingAccountId = clearingAccount });
            Assert.Equal(HttpStatusCode.UnprocessableEntity, rejected.StatusCode);
            var problem = await AssertTraceAsync(rejected);
            Assert.Equal("FI.ASSET_MAP.ACCOUNT_INVALID", problem.GetProperty("errorCode").GetString());
            Assert.Equal(reason, problem.GetProperty("reason").GetString());
        }

        using var empty = await SendAsync(client, HttpMethod.Get, path, viewer, company);
        Assert.Equal(HttpStatusCode.OK, empty.StatusCode);
        Assert.False((await ReadAsync(empty)).GetProperty("configured").GetBoolean());
        Assert.Equal(before, await CountsAsync(company));
    }

    [Fact]
    public async Task FI_FA_MAP_HTTP_InvalidFieldsReturn400WithoutWritingMapGlOrAudit()
    {
        var company = await CreateCompanyAsync();
        var assetClass = await CreateClassAsync(company);
        var (assetAccount, clearingAccount) = await CreateMappingAccountsAsync(company);
        var role = await CreateRoleAsync(FixedAssetAccountMapService.ViewPermission,
            FixedAssetAccountMapService.EditPermission);
        var (userId, token) = await CreateUserAsync();
        await AssignAsync(userId, company, role);
        using var client = factory.CreateClient();
        var path = "/api/v1/fa/asset-account-maps/" + assetClass;
        var before = await CountsAsync(company);

        using var zeroClass = await SendAsync(client, HttpMethod.Get,
            "/api/v1/fa/asset-account-maps/0", token, company);
        Assert.Equal(HttpStatusCode.BadRequest, zeroClass.StatusCode);
        Assert.True((await AssertTraceAsync(zeroClass)).GetProperty("errors")
            .TryGetProperty("assetClassId", out _));

        foreach (var (body, field) in new (object Body, string Field)[]
        {
            (new { version = -1, assetAccountId = assetAccount, clearingAccountId = clearingAccount }, "version"),
            (new { version = 0, assetAccountId = 0L, clearingAccountId = clearingAccount }, "assetAccountId"),
            (new { version = 0, assetAccountId = assetAccount, clearingAccountId = 0L }, "clearingAccountId"),
            (new { version = 0, assetAccountId = assetAccount, clearingAccountId = assetAccount }, "clearingAccountId")
        })
        {
            using var rejected = await SendAsync(client, HttpMethod.Put, path, token, company, body);
            Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
            Assert.True((await AssertTraceAsync(rejected)).GetProperty("errors").TryGetProperty(field, out _));
            Assert.Equal(before, await CountsAsync(company));
        }

        using var empty = await SendAsync(client, HttpMethod.Get, path, token, company);
        Assert.Equal(HttpStatusCode.OK, empty.StatusCode);
        Assert.False((await ReadAsync(empty)).GetProperty("configured").GetBoolean());
    }

    [Fact]
    public async Task FI_FA_MAP_HTTP_IneligibleAccountsReturnNamed422WithoutWrites()
    {
        var company = await CreateCompanyAsync();
        var assetClass = await CreateClassAsync(company);
        var (assetAccount, clearingAccount) = await CreateMappingAccountsAsync(company);
        var role = await CreateRoleAsync(FixedAssetAccountMapService.ViewPermission,
            FixedAssetAccountMapService.EditPermission);
        var (userId, token) = await CreateUserAsync();
        await AssignAsync(userId, company, role);
        using var client = factory.CreateClient();
        var path = "/api/v1/fa/asset-account-maps/" + assetClass;
        var before = await CountsAsync(company);

        await SetAccountActiveAsync(assetAccount, false);
        await AssertRejectedAsync(assetAccount, clearingAccount, "AssetAccountInactive");
        await SetAccountActiveAsync(assetAccount, true);
        await AssertRejectedAsync(clearingAccount, assetAccount, "AssetAccountWrongType");

        var assetParent = await AccountParentAsync(assetAccount);
        await AssertRejectedAsync(assetParent, clearingAccount, "AssetAccountNotPostable");
        using var empty = await SendAsync(client, HttpMethod.Get, path, token, company);
        Assert.Equal(HttpStatusCode.OK, empty.StatusCode);
        Assert.False((await ReadAsync(empty)).GetProperty("configured").GetBoolean());
        Assert.Equal(before, await CountsAsync(company));

        async Task AssertRejectedAsync(long debit, long credit, string reason)
        {
            using var response = await SendAsync(client, HttpMethod.Put, path, token, company,
                new { version = 0, assetAccountId = debit, clearingAccountId = credit });
            Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
            var problem = await AssertTraceAsync(response);
            Assert.Equal("FI.ASSET_MAP.ACCOUNT_INVALID", problem.GetProperty("errorCode").GetString());
            Assert.Equal(reason, problem.GetProperty("reason").GetString());
            Assert.Equal(before, await CountsAsync(company));
        }
    }

    [Fact]
    public async Task FI_FA_MAP_HTTP_TwoClientsEditingOneVersionCommitOnlyOneMap()
    {
        var company = await CreateCompanyAsync();
        var assetClass = await CreateClassAsync(company);
        var (assetAccount, clearingAccount) = await CreateMappingAccountsAsync(company);
        var (otherAsset, otherClearing) = await CreateAlternativeMappingAccountsAsync(company, assetAccount, clearingAccount);
        var role = await CreateRoleAsync(FixedAssetAccountMapService.ViewPermission,
            FixedAssetAccountMapService.EditPermission);
        var (userId, token) = await CreateUserAsync();
        await AssignAsync(userId, company, role);
        using var firstClient = factory.CreateClient();
        using var secondClient = factory.CreateClient();
        var path = "/api/v1/fa/asset-account-maps/" + assetClass;
        using var created = await SendAsync(firstClient, HttpMethod.Put, path, token, company,
            new { version = 0, assetAccountId = assetAccount, clearingAccountId = clearingAccount });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var initialVersion = (await ReadAsync(created)).GetProperty("version").GetInt32();
        var before = await CountsAsync(company);

        var firstTask = SendAsync(firstClient, HttpMethod.Put, path, token, company,
            new { version = initialVersion, assetAccountId = otherAsset, clearingAccountId = clearingAccount });
        var secondTask = SendAsync(secondClient, HttpMethod.Put, path, token, company,
            new { version = initialVersion, assetAccountId = assetAccount, clearingAccountId = otherClearing });
        var results = await Task.WhenAll(firstTask, secondTask);
        using var first = results[0];
        using var second = results[1];
        Assert.Equal(1, results.Count(x => x.StatusCode == HttpStatusCode.OK));
        Assert.Equal(1, results.Count(x => x.StatusCode == HttpStatusCode.Conflict));
        var winner = await ReadAsync(results.Single(x => x.StatusCode == HttpStatusCode.OK));
        var loser = await AssertTraceAsync(results.Single(x => x.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(FixedAssetAccountMapService.VersionConflict, loser.GetProperty("errorCode").GetString());
        Assert.Equal(initialVersion + 1, winner.GetProperty("version").GetInt32());
        using var reloaded = await SendAsync(firstClient, HttpMethod.Get, path, token, company);
        Assert.Equal(HttpStatusCode.OK, reloaded.StatusCode);
        var persisted = await ReadAsync(reloaded);
        Assert.Equal(winner.GetProperty("assetAccountId").GetInt64(), persisted.GetProperty("assetAccountId").GetInt64());
        Assert.Equal(winner.GetProperty("clearingAccountId").GetInt64(), persisted.GetProperty("clearingAccountId").GetInt64());
        Assert.Equal(initialVersion + 1, persisted.GetProperty("version").GetInt32());
        var after = await CountsAsync(company);
        Assert.Equal(before.Asset, after.Asset);
        Assert.Equal(before.Gl, after.Gl);
        Assert.Equal(before.Audit + 1, after.Audit);
    }

    [Fact]
    public async Task FI_FA_MAP_HTTP_UnexpectedMapReadFailureReturns500TraceWithoutWriting()
    {
        var company = await CreateCompanyAsync();
        var assetClass = await CreateClassAsync(company);
        var role = await CreateRoleAsync(FixedAssetAccountMapService.ViewPermission);
        var (userId, token) = await CreateUserAsync();
        await AssignAsync(userId, company, role);
        using var client = factory.CreateClient();
        var path = "/api/v1/fa/asset-account-maps/" + assetClass;
        var before = await CountsAsync(company);

        var fault = new FailAssetRead("fa_asset_account_map");
        await using var brokenFactory = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddDbContext<MyErpDbContext>((_, options) => options.AddInterceptors(fault))));
        using var brokenClient = brokenFactory.CreateClient();
        await using var brokenScope = brokenFactory.Services.CreateAsyncScope();
        var username = await brokenScope.ServiceProvider.GetRequiredService<MyErpDbContext>()
            .Set<MyERP.Modules.System.Domain.SystemUser>().Where(x => x.Id == userId)
            .Select(x => x.Username).SingleAsync(Ct);
        var challenge = await brokenScope.ServiceProvider.GetRequiredService<CaptchaService>().CreateAsync(Ct);
        using var login = await brokenClient.PostAsJsonAsync("/api/v1/sys/auth/login",
            new { username, password = Password, captchaId = challenge.Id, captchaCode = challenge.Code }, Ct);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var brokenToken = (await ReadAsync(login)).GetProperty("accessToken").GetString();
        fault.Armed = true;
        using var failed = await SendAsync(brokenClient, HttpMethod.Get, path, brokenToken, company);
        Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
        await AssertTraceAsync(failed);
        Assert.DoesNotContain("simulated asset read fault", await failed.Content.ReadAsStringAsync(Ct),
            StringComparison.Ordinal);
        Assert.True(fault.Triggered);
        Assert.Equal(before, await CountsAsync(company));
        using var after = await SendAsync(client, HttpMethod.Get, path, token, company);
        Assert.Equal(HttpStatusCode.OK, after.StatusCode);
        Assert.False((await ReadAsync(after)).GetProperty("configured").GetBoolean());
    }

    [Fact]
    public async Task FI_FA_DRAFT_HTTP_AuthorizedBoundaryKeepsRejectedWritesOutOfAssetGlAndAudit()
    {
        var company = await CreateCompanyAsync();
        var otherCompany = await CreateCompanyAsync();
        var assetClass = await CreateClassAsync(company);
        var viewRole = await CreateRoleAsync(FixedAssetDraftService.ViewPermission);
        var writeRole = await CreateRoleAsync(FixedAssetDraftService.CreatePermission, FixedAssetDraftService.EditPermission);
        var (viewerId, viewer) = await CreateUserAsync();
        var (writerId, writer) = await CreateUserAsync();
        await AssignAsync(viewerId, company, viewRole);
        await AssignAsync(writerId, company, writeRole);
        using var client = factory.CreateClient();
        var code = "FA" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();
        var draft = new { assetCode = code, description = "Machine", assetClassId = assetClass,
            acquisitionDate = "2026-12-01", inServiceDate = "2026-12-01", cost = 1000m,
            residual = 100m, usefulLifeMonths = 12, sourceReference = "PO-1" };

        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(client, HttpMethod.Get, Path + "/1", null, company)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(client, HttpMethod.Post, Path, viewer, company, draft)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(client, HttpMethod.Get, Path + "/1", writer, company)).StatusCode);
        var before = await CountsAsync(company);
        var created = await SendAsync(client, HttpMethod.Post, Path, writer, company, draft);
        Assert.True(created.StatusCode == HttpStatusCode.Created, await created.Content.ReadAsStringAsync(Ct));
        var card = await ReadAsync(created);
        var id = card.GetProperty("id").GetInt64();
        var version = card.GetProperty("version").GetInt32();
        Assert.Equal(code, card.GetProperty("assetCode").GetString());
        var afterCreate = await CountsAsync(company);
        Assert.Equal(before.Asset + 1, afterCreate.Asset);
        Assert.Equal(before.Gl, afterCreate.Gl);
        Assert.Equal(before.Audit + 1, afterCreate.Audit);

        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(client, HttpMethod.Get, Path + "/" + id, viewer, otherCompany)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(client, HttpMethod.Put, Path + "/" + id, viewer, company,
            new { version, draft })).StatusCode);
        var got = await SendAsync(client, HttpMethod.Get, Path + "/" + id, viewer, company);
        Assert.Equal(HttpStatusCode.OK, got.StatusCode);
        Assert.Equal(code, (await ReadAsync(got)).GetProperty("assetCode").GetString());

        var invalidId = await SendAsync(client, HttpMethod.Get, Path + "/0", viewer, company);
        Assert.Equal(HttpStatusCode.BadRequest, invalidId.StatusCode);
        Assert.True((await AssertTraceAsync(invalidId)).GetProperty("errors").TryGetProperty("id", out _));
        var missing = await SendAsync(client, HttpMethod.Get, Path + "/" + (id + 999999), viewer, company);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(FixedAssetDraftService.NotFoundCode, (await AssertTraceAsync(missing)).GetProperty("errorCode").GetString());
        var duplicate = await SendAsync(client, HttpMethod.Post, Path, writer, company, draft);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(FixedAssetDraftService.DuplicateCode, (await AssertTraceAsync(duplicate)).GetProperty("errorCode").GetString());
        var invalid = await SendAsync(client, HttpMethod.Post, Path, writer, company,
            draft with { cost = 0m, assetCode = code + "X" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.True((await AssertTraceAsync(invalid)).GetProperty("errors").TryGetProperty("cost", out _));
        Assert.Equal(afterCreate, await CountsAsync(company));

        var edited = await SendAsync(client, HttpMethod.Put, Path + "/" + id, writer, company,
            new { version, draft = draft with { description = "Edited machine" } });
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        var editedCard = await ReadAsync(edited);
        Assert.Equal("Edited machine", editedCard.GetProperty("description").GetString());
        var afterEdit = await CountsAsync(company);
        Assert.Equal(afterCreate.Asset, afterEdit.Asset);
        Assert.Equal(afterCreate.Gl, afterEdit.Gl);
        Assert.True(afterEdit.Audit > afterCreate.Audit);

        var stale = await SendAsync(client, HttpMethod.Put, Path + "/" + id, writer, company,
            new { version, draft });
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        await AssertTraceAsync(stale);
        var immutable = await SendAsync(client, HttpMethod.Put, Path + "/" + id, writer, company,
            new { version = editedCard.GetProperty("version").GetInt32(), draft = draft with { assetCode = code + "X" } });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, immutable.StatusCode);
        Assert.Equal("FI.ASSET.CODE_IMMUTABLE", (await AssertTraceAsync(immutable)).GetProperty("errorCode").GetString());
        Assert.Equal(afterEdit, await CountsAsync(company));

        await SetStatusAsync(id, "Pending");
        var pending = await SendAsync(client, HttpMethod.Put, Path + "/" + id, writer, company,
            new { version = editedCard.GetProperty("version").GetInt32(), draft });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, pending.StatusCode);
        Assert.Equal(FixedAssetDraftService.InvalidStatusCode, (await AssertTraceAsync(pending)).GetProperty("errorCode").GetString());
        Assert.Equal(afterEdit, await CountsAsync(company));
    }

    [Fact]
    public async Task FI_FA_DRAFT_HTTP_InactiveDeletedClassAndPostedDeletedCardCannotChangeData()
    {
        var company = await CreateCompanyAsync();
        var assetClass = await CreateClassAsync(company);
        var role = await CreateRoleAsync(FixedAssetDraftService.ViewPermission,
            FixedAssetDraftService.CreatePermission, FixedAssetDraftService.EditPermission);
        var (userId, token) = await CreateUserAsync();
        await AssignAsync(userId, company, role);
        using var client = factory.CreateClient();
        var draft = new { assetCode = "FA" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(),
            description = "Machine", assetClassId = assetClass, acquisitionDate = "2026-12-01",
            inServiceDate = "2026-12-01", cost = 1000m, residual = 100m,
            usefulLifeMonths = 12, sourceReference = "PO-1" };
        var created = await SendAsync(client, HttpMethod.Post, Path, token, company, draft);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var card = await ReadAsync(created);
        var id = card.GetProperty("id").GetInt64();
        var version = card.GetProperty("version").GetInt32();
        var initial = await CountsAsync(company);

        await SetClassStateAsync(assetClass, false, false);
        var inactive = await SendAsync(client, HttpMethod.Post, Path, token, company,
            draft with { assetCode = draft.assetCode + "I" });
        Assert.Equal(HttpStatusCode.BadRequest, inactive.StatusCode);
        Assert.True((await AssertTraceAsync(inactive)).GetProperty("errors").TryGetProperty("assetClassId", out _));
        Assert.Equal(initial, await CountsAsync(company));

        await SetClassStateAsync(assetClass, true, true);
        var deletedClass = await SendAsync(client, HttpMethod.Post, Path, token, company,
            draft with { assetCode = draft.assetCode + "D" });
        Assert.Equal(HttpStatusCode.BadRequest, deletedClass.StatusCode);
        Assert.True((await AssertTraceAsync(deletedClass)).GetProperty("errors").TryGetProperty("assetClassId", out _));
        Assert.Equal(initial, await CountsAsync(company));

        await SetStatusAsync(id, "Posted");
        var posted = await SendAsync(client, HttpMethod.Put, Path + "/" + id, token, company,
            new { version, draft });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, posted.StatusCode);
        Assert.Equal(FixedAssetDraftService.InvalidStatusCode,
            (await AssertTraceAsync(posted)).GetProperty("errorCode").GetString());
        Assert.Equal(initial, await CountsAsync(company));

        await SetStatusAsync(id, "Draft");
        await SoftDeleteAsync(id);
        var hidden = await SendAsync(client, HttpMethod.Get, Path + "/" + id, token, company);
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        await AssertTraceAsync(hidden);
        var editDeleted = await SendAsync(client, HttpMethod.Put, Path + "/" + id, token, company,
            new { version, draft });
        Assert.Equal(HttpStatusCode.NotFound, editDeleted.StatusCode);
        await AssertTraceAsync(editDeleted);
        Assert.Equal(initial, await CountsAsync(company));

        await SetClassStateAsync(assetClass, true, false);
        var reusedCode = await SendAsync(client, HttpMethod.Post, Path, token, company, draft);
        Assert.Equal(HttpStatusCode.Conflict, reusedCode.StatusCode);
        var conflict = await ReadAsync(reusedCode);
        Assert.Equal(FixedAssetDraftService.DuplicateCode, conflict.GetProperty("errorCode").GetString());
        Assert.False(string.IsNullOrWhiteSpace(conflict.GetProperty("traceId").GetString()));
        Assert.Equal(initial, await CountsAsync(company));
    }

    [Fact]
    public async Task FI_FA_DRAFT_HTTP_UnexpectedAssetReadFailureReturnsTraceWithoutWriting()
    {
        var company = await CreateCompanyAsync();
        var assetClass = await CreateClassAsync(company);
        var role = await CreateRoleAsync(FixedAssetDraftService.ViewPermission, FixedAssetDraftService.CreatePermission);
        var (userId, token) = await CreateUserAsync();
        await AssignAsync(userId, company, role);
        using var client = factory.CreateClient();
        var draft = new { assetCode = "FA" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(),
            description = "Machine", assetClassId = assetClass, acquisitionDate = "2026-12-01",
            inServiceDate = "2026-12-01", cost = 1000m, residual = 100m,
            usefulLifeMonths = 12, sourceReference = "PO-1" };
        var created = await SendAsync(client, HttpMethod.Post, Path, token, company, draft);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await ReadAsync(created)).GetProperty("id").GetInt64();
        var before = await CountsAsync(company);

        var fault = new FailAssetRead();
        await using var brokenFactory = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddDbContext<MyErpDbContext>((_, options) => options.AddInterceptors(fault))));
        using var brokenClient = brokenFactory.CreateClient();
        await using var brokenScope = brokenFactory.Services.CreateAsyncScope();
        var username = await brokenScope.ServiceProvider.GetRequiredService<MyErpDbContext>()
            .Set<MyERP.Modules.System.Domain.SystemUser>().Where(x => x.Id == userId)
            .Select(x => x.Username).SingleAsync(Ct);
        var challenge = await brokenScope.ServiceProvider.GetRequiredService<CaptchaService>().CreateAsync(Ct);
        var login = await brokenClient.PostAsJsonAsync("/api/v1/sys/auth/login",
            new { username, password = Password, captchaId = challenge.Id, captchaCode = challenge.Code }, Ct);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var brokenToken = (await ReadAsync(login)).GetProperty("accessToken").GetString();
        fault.Armed = true;
        var failed = await SendAsync(brokenClient, HttpMethod.Get, Path + "/" + id, brokenToken, company);
        Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
        await AssertTraceAsync(failed);
        Assert.DoesNotContain("simulated asset read fault", await failed.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        Assert.True(fault.Triggered);
        Assert.Equal(before, await CountsAsync(company));
        var after = await SendAsync(client, HttpMethod.Get, Path + "/" + id, token, company);
        Assert.Equal(HttpStatusCode.OK, after.StatusCode);
        Assert.Equal(draft.assetCode, (await ReadAsync(after)).GetProperty("assetCode").GetString());
    }

    [Fact]
    public async Task FI_FA_DRAFT_HTTP_TwoConnectionsEditingOneVersionCommitOnlyOneChange()
    {
        var company = await CreateCompanyAsync();
        var assetClass = await CreateClassAsync(company);
        var role = await CreateRoleAsync(FixedAssetDraftService.ViewPermission,
            FixedAssetDraftService.CreatePermission, FixedAssetDraftService.EditPermission);
        var (userId, token) = await CreateUserAsync();
        await AssignAsync(userId, company, role);
        using var firstClient = factory.CreateClient();
        using var secondClient = factory.CreateClient();
        var draft = new { assetCode = "FA" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(),
            description = "Machine", assetClassId = assetClass, acquisitionDate = "2026-12-01",
            inServiceDate = "2026-12-01", cost = 1000m, residual = 100m,
            usefulLifeMonths = 12, sourceReference = "PO-1" };
        using var created = await SendAsync(firstClient, HttpMethod.Post, Path, token, company, draft);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var original = await ReadAsync(created);
        var id = original.GetProperty("id").GetInt64();
        var version = original.GetProperty("version").GetInt32();
        var before = await CountsAsync(company);

        var firstTask = SendAsync(firstClient, HttpMethod.Put, Path + "/" + id, token, company,
            new { version, draft = draft with { description = "First editor" } });
        var secondTask = SendAsync(secondClient, HttpMethod.Put, Path + "/" + id, token, company,
            new { version, draft = draft with { description = "Second editor" } });
        var results = await Task.WhenAll(firstTask, secondTask);
        using var first = results[0];
        using var second = results[1];
        Assert.Equal(1, results.Count(x => x.StatusCode == HttpStatusCode.OK));
        Assert.Equal(1, results.Count(x => x.StatusCode == HttpStatusCode.Conflict));
        var winner = await ReadAsync(results.Single(x => x.StatusCode == HttpStatusCode.OK));
        var loser = await AssertTraceAsync(results.Single(x => x.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal("COMMON.CONCURRENCY.CONFLICT", loser.GetProperty("errorCode").GetString());
        Assert.Equal(version + 1, winner.GetProperty("version").GetInt32());

        using var reloaded = await SendAsync(firstClient, HttpMethod.Get, Path + "/" + id, token, company);
        Assert.Equal(HttpStatusCode.OK, reloaded.StatusCode);
        var persisted = await ReadAsync(reloaded);
        Assert.Equal(winner.GetProperty("description").GetString(), persisted.GetProperty("description").GetString());
        Assert.Equal(version + 1, persisted.GetProperty("version").GetInt32());
        var after = await CountsAsync(company);
        Assert.Equal(before.Asset, after.Asset);
        Assert.Equal(before.Gl, after.Gl);
        Assert.Equal(before.Audit + 1, after.Audit);
    }

    [Fact]
    public async Task FI_FA_DRAFT_HTTP_InvalidLengthsScaleAndDateNameFieldsWithoutWriting()
    {
        var company = await CreateCompanyAsync();
        var assetClass = await CreateClassAsync(company);
        var role = await CreateRoleAsync(FixedAssetDraftService.CreatePermission);
        var (userId, token) = await CreateUserAsync();
        await AssignAsync(userId, company, role);
        using var client = factory.CreateClient();
        var draft = new { assetCode = "FA" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(),
            description = "Machine", assetClassId = assetClass, acquisitionDate = "2026-12-01",
            inServiceDate = "2026-12-01", cost = 1000m, residual = 100m,
            usefulLifeMonths = 12, sourceReference = "PO-1" };
        var before = await CountsAsync(company);

        var cases = new (object Body, string Field)[]
        {
            (draft with { assetCode = new string('A', 31) }, "assetCode"),
            (draft with { description = new string('M', 201) }, "description"),
            (draft with { cost = 1000.001m }, "cost"),
            (draft with { residual = 100.001m }, "residual"),
            (draft with { inServiceDate = "2026-11-30" }, "inServiceDate"),
            (draft with { usefulLifeMonths = 601 }, "usefulLifeMonths"),
            (draft with { sourceReference = new string('P', 101) }, "sourceReference")
        };
        foreach (var (body, field) in cases)
        {
            using var response = await SendAsync(client, HttpMethod.Post, Path, token, company, body);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var problem = await AssertTraceAsync(response);
            Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _), field);
            Assert.Equal(before, await CountsAsync(company));
        }
    }

    private sealed class FailAssetRead(string table = "fa_asset") : DbCommandInterceptor
    {
        public bool Armed { get; set; }
        public bool Triggered { get; private set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            if (Armed && command.CommandText.Contains(table, StringComparison.OrdinalIgnoreCase))
            {
                Triggered = true;
                throw new InvalidOperationException("simulated asset read fault");
            }
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    private static async Task<JsonElement> AssertTraceAsync(HttpResponseMessage response)
    {
        var body = await ReadAsync(response);
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("traceId").GetString()));
        return body;
    }

    private async Task<(int Asset, int Gl, int Audit)> CountsAsync(long company)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MyErpDbContext>();
        var asset = await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM dbo.fa_asset WHERE company_id = {0}", company).SingleAsync(Ct);
        var gl = await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM dbo.gl_journal WHERE company_id = {0}", company).SingleAsync(Ct);
        var audit = await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM dbo.sys_audit_log WHERE company_id = {0}", company).SingleAsync(Ct);
        return (asset, gl, audit);
    }

    private async Task SetStatusAsync(long id, string status)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MyErpDbContext>();
        await db.Database.ExecuteSqlRawAsync("UPDATE dbo.fa_asset SET status = {0} WHERE id = {1}", [status, id], Ct);
    }

    private async Task SetClassStateAsync(long id, bool active, bool deleted)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MyErpDbContext>();
        await db.Database.ExecuteSqlRawAsync(
            "UPDATE dbo.md_asset_class SET is_active = {0}, is_deleted = {1} WHERE id = {2}",
            [active, deleted, id], Ct);
    }

    private async Task SetPeriodStateAsync(long company, string status)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MyErpDbContext>();
        await db.Database.ExecuteSqlRawAsync(
            "UPDATE dbo.gl_period SET status = {0}, version = version + 1 WHERE company_id = {1} AND start_date = '2026-12-01' AND end_date = '2026-12-31'",
            [status, company], Ct);
    }

    private async Task SetAccountActiveAsync(long id, bool active)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MyErpDbContext>();
        await db.Database.ExecuteSqlRawAsync("UPDATE dbo.md_account SET is_active = {0} WHERE id = {1}",
            [active, id], Ct);
    }

    private async Task<long> AccountParentAsync(long id)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MyErpDbContext>();
        return await db.Database.SqlQueryRaw<long>(
            "SELECT parent_id AS [Value] FROM dbo.md_account WHERE id = {0}", id).SingleAsync(Ct);
    }

    private async Task SoftDeleteAsync(long id)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MyErpDbContext>();
        await db.Database.ExecuteSqlRawAsync(
            "UPDATE dbo.fa_asset SET is_deleted = 1, deleted_at = SYSUTCDATETIME() WHERE id = {0}", [id], Ct);
    }

    private async Task<long> CreateCompanyAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<OrganizationService>()
            .CreateCompanyAsync("FA" + Guid.NewGuid().ToString("N")[..12], "Company", Ct)).Id;
    }

    private async Task<long> CreateClassAsync(long company)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MyErpDbContext>();
        var entity = new MyERP.Modules.MasterData.Domain.AssetClass
        { CompanyId = company, Code = "FA" + Guid.NewGuid().ToString("N")[..12], Name = "Plant", IsActive = true };
        db.Add(entity);
        db.Add(new MyERP.Modules.MasterData.Domain.Currency
        { CompanyId = company, Code = "TWD", Name = "Taiwan dollar", DecimalPlaces = 2, IsBase = true, IsActive = true });
        await db.SaveChangesAsync(Ct);
        return entity.Id;
    }

    private async Task<(long Asset, long Clearing)> CreateMappingAccountsAsync(long company)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MyErpDbContext>();
        var assetRoot = new MyERP.Modules.MasterData.Domain.Account
        { CompanyId = company, Code = "1", Name = "Assets", AccountType = "Asset", IsActive = true };
        var liabilityRoot = new MyERP.Modules.MasterData.Domain.Account
        { CompanyId = company, Code = "2", Name = "Liabilities", AccountType = "Liability",
            BalanceDirection = "Credit", IsActive = true };
        db.AddRange(assetRoot, liabilityRoot);
        await db.SaveChangesAsync(Ct);
        var asset = new MyERP.Modules.MasterData.Domain.Account
        { CompanyId = company, Code = "1601", Name = "Fixed assets", ParentId = assetRoot.Id,
            AccountType = "Asset", IsActive = true };
        var clearing = new MyERP.Modules.MasterData.Domain.Account
        { CompanyId = company, Code = "2201", Name = "Acquisition clearing", ParentId = liabilityRoot.Id,
            AccountType = "Liability", BalanceDirection = "Credit", IsActive = true };
        db.AddRange(asset, clearing);
        await db.SaveChangesAsync(Ct);
        return (asset.Id, clearing.Id);
    }

    private async Task<(long Asset, long Clearing)> CreateAlternativeMappingAccountsAsync(
        long company, long assetAccount, long clearingAccount)
    {
        var assetRoot = await AccountParentAsync(assetAccount);
        var clearingRoot = await AccountParentAsync(clearingAccount);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MyErpDbContext>();
        var asset = new MyERP.Modules.MasterData.Domain.Account
        { CompanyId = company, Code = "1602", Name = "Other fixed assets", ParentId = assetRoot,
            AccountType = "Asset", IsActive = true };
        var clearing = new MyERP.Modules.MasterData.Domain.Account
        { CompanyId = company, Code = "2202", Name = "Other clearing", ParentId = clearingRoot,
            AccountType = "Liability", BalanceDirection = "Credit", IsActive = true };
        db.AddRange(asset, clearing);
        await db.SaveChangesAsync(Ct);
        return (asset.Id, clearing.Id);
    }

    private async Task<long> CreateRoleAsync(params string[] permissions)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<RoleService>()
            .CreateAsync(new RoleInput("FA" + Guid.NewGuid().ToString("N")[..12], "Role", null,
                DataScope.Company, false, permissions), Ct)).Id;
    }

    private async Task AssignAsync(long userId, long companyId, params long[] roles)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<RoleService>()
            .AssignAsync(userId, companyId, new UserCompanyAssignment(null, null, false, true, roles), Ct);
    }

    private async Task<(long Id, string Token)> CreateUserAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var username = "fa" + Guid.NewGuid().ToString("N")[..20];
        var user = await scope.ServiceProvider.GetRequiredService<SystemUserService>().CreateAsync(username, Password, Ct);
        var challenge = await scope.ServiceProvider.GetRequiredService<CaptchaService>().CreateAsync(Ct);
        using var client = factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/v1/sys/auth/login",
            new { username, password = Password, captchaId = challenge.Id, captchaCode = challenge.Code }, Ct);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        return (user.Id, (await ReadAsync(login)).GetProperty("accessToken").GetString()!);
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path,
        string? token, long? companyId, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (companyId is { } id) request.Headers.Add("X-Company-Id", id.ToString(CultureInfo.InvariantCulture));
        if (body is not null) request.Content = JsonContent.Create(body);
        return await client.SendAsync(request, Ct);
    }

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(Ct);

    private sealed class ApiFactory(TestDatabase database) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            database.UseTestDatabase(builder);
            builder.UseSetting("App:Logging:FileEnabled", "false");
        }
    }
}
