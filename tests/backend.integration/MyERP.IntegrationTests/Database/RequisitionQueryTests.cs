using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Purchasing.Application;
using MyERP.Modules.Purchasing.Domain;
using MyERP.Modules.Purchasing.Infrastructure;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;

namespace MyERP.IntegrationTests.Database;

public sealed class RequisitionQueryTests(TestDatabase database)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private MyErpDbContext Context(long companyId)
    {
        var company = new FixedCompany(companyId);
        var stamper = new AuditStamper(new FixedClock(new DateTime(2026, 10, 19)), new FixedUser(7), company);
        return new MyErpDbContext(new DbContextOptionsBuilder<MyErpDbContext>()
            .UseMyErpSqlServer(database.ConnectionString)
            .AddInterceptors(new AuditSaveChangesInterceptor(stamper)).Options,
            [new RequisitionDbModel()], company);
    }

    [Fact]
    public async Task ListFiltersAndPagesSavedHeadersWithoutExposingOtherCompanies()
    {
        var companyId = TestCompanies.Next();
        await using var db = Context(companyId);
        var first = new Requisition { CompanyId = companyId, DocumentNo = "PUR-A", BusinessDate = new DateOnly(2028, 2, 29), RequesterId = 7 };
        first.Lines.Add(new RequisitionLine { CompanyId = companyId, LineNo = 1, ItemId = 11, RequiredDate = new DateOnly(2028, 3, 1), Quantity = 1.123456m });
        var second = new Requisition { CompanyId = companyId, DocumentNo = "PUR-B", BusinessDate = new DateOnly(2028, 3, 1), RequesterId = 8 };
        db.AddRange(first, second);
        await db.SaveChangesAsync(Ct);
        var authorization = new FixedAuthorization(new UserCompanyAuthorization(7, companyId, null, null, false,
            new Dictionary<string, DataScope> { ["PUR.REQUISITION.VIEW"] = DataScope.Company }));
        var query = new RequisitionQueryService(db, new RequisitionCompanyAccess(new FixedCompany(companyId)), authorization);
        var page = await query.ListAsync(new RequisitionQuery { PageSize = 1, Sort = "-documentNo" }, Ct);
        Assert.Equal(2, page.TotalCount);
        Assert.Equal("PUR-B", Assert.Single(page.Items).DocumentNo);
        var filtered = await query.ListAsync(new RequisitionQuery { Keyword = "PUR-A", From = new DateOnly(2028, 2, 29), To = new DateOnly(2028, 2, 29), RequesterId = 7 }, Ct);
        Assert.Equal(first.Id, Assert.Single(filtered.Items).Id);
        var detail = await query.GetAsync(first.Id, Ct);
        Assert.Equal(1.123456m, Assert.Single(detail.Lines).Quantity);
        Assert.Equal(first.Version, detail.Version);
        var otherCompanyId = TestCompanies.Next();
        await using var other = Context(otherCompanyId);
        var otherQuery = new RequisitionQueryService(other, new RequisitionCompanyAccess(new FixedCompany(otherCompanyId)),
            new FixedAuthorization(new UserCompanyAuthorization(7, otherCompanyId, null, null, false,
                new Dictionary<string, DataScope> { ["PUR.REQUISITION.VIEW"] = DataScope.Company })));
        Assert.Empty((await otherQuery.ListAsync(new RequisitionQuery(), Ct)).Items);
        await Assert.ThrowsAsync<NotFoundException>(() => otherQuery.GetAsync(first.Id, Ct));
        foreach (var invalid in new[] { new RequisitionQuery { PageSize = 0 },
            new RequisitionQuery { Sort = "requesterId" },
            new RequisitionQuery { From = new DateOnly(2028, 3, 2), To = new DateOnly(2028, 3, 1) },
            new RequisitionQuery { RequesterId = 0 },
            new RequisitionQuery { Status = (RequisitionStatus)99 } })
            await Assert.ThrowsAsync<RequestValidationException>(() => query.ListAsync(invalid, Ct));
        first.IsDeleted = true;
        first.DeletedAt = new DateTime(2026, 10, 19);
        await db.SaveChangesAsync(Ct);
        Assert.Equal(1, (await query.ListAsync(new RequisitionQuery(), Ct)).TotalCount);
        await Assert.ThrowsAsync<NotFoundException>(() => query.GetAsync(first.Id, Ct));
    }

    [Fact]
    public async Task ViewScopeFiltersListAndDetailForSelfDepartmentAndBranch()
    {
        var companyId = TestCompanies.Next();
        await using var db = Context(companyId);
        var self = new Requisition { CompanyId = companyId, DocumentNo = "PUR-SELF", BusinessDate = new DateOnly(2028, 1, 1),
            RequesterId = 7, BranchId = 10, DepartmentId = 20 };
        var sameDepartment = new Requisition { CompanyId = companyId, DocumentNo = "PUR-DEPT", BusinessDate = new DateOnly(2028, 1, 1),
            RequesterId = 8, BranchId = 10, DepartmentId = 20 };
        var sameBranch = new Requisition { CompanyId = companyId, DocumentNo = "PUR-BRANCH", BusinessDate = new DateOnly(2028, 1, 1),
            RequesterId = 9, BranchId = 10, DepartmentId = 21 };
        var otherBranch = new Requisition { CompanyId = companyId, DocumentNo = "PUR-OTHER", BusinessDate = new DateOnly(2028, 1, 1),
            RequesterId = 10, BranchId = 11, DepartmentId = 22 };
        db.AddRange(self, sameDepartment, sameBranch, otherBranch);
        await db.SaveChangesAsync(Ct);
        foreach (var (scope, expectedCount) in new[] { (DataScope.Self, 1L), (DataScope.Department, 2L),
            (DataScope.Branch, 3L), (DataScope.Company, 4L) })
        {
            var auth = new FixedAuthorization(new UserCompanyAuthorization(7, companyId, 10, 20, false,
                new Dictionary<string, DataScope> { ["PUR.REQUISITION.VIEW"] = scope }));
            var query = new RequisitionQueryService(db, new RequisitionCompanyAccess(new FixedCompany(companyId)), auth);
            Assert.Equal(expectedCount, (await query.ListAsync(new RequisitionQuery(), Ct)).TotalCount);
            if (scope == DataScope.Company)
                Assert.Equal(otherBranch.Id, (await query.GetAsync(otherBranch.Id, Ct)).Id);
            else
                await Assert.ThrowsAsync<NotFoundException>(() => query.GetAsync(otherBranch.Id, Ct));
        }
        var missingPermission = new RequisitionQueryService(db,
            new RequisitionCompanyAccess(new FixedCompany(companyId)),
            new FixedAuthorization(new UserCompanyAuthorization(7, companyId, 10, 20, false,
                new Dictionary<string, DataScope>())));
        await Assert.ThrowsAsync<ForbiddenException>(() => missingPermission.ListAsync(new RequisitionQuery(), Ct));
        var noOrganization = new RequisitionQueryService(db,
            new RequisitionCompanyAccess(new FixedCompany(companyId)),
            new FixedAuthorization(new UserCompanyAuthorization(7, companyId, null, null, false,
                new Dictionary<string, DataScope> { ["PUR.REQUISITION.VIEW"] = DataScope.Branch })));
        Assert.Equal(self.Id, Assert.Single((await noOrganization.ListAsync(new RequisitionQuery(), Ct)).Items).Id);
    }

    [Fact]
    public async Task ListDetailAndRequesterOptionsShowSysUserNamesWithinViewScope()
    {
        var companyId = TestCompanies.Next();
        await using var db = Context(companyId);
        var mine = new Requisition { CompanyId = companyId, DocumentNo = "PUR-NAME-A", BusinessDate = new DateOnly(2028, 2, 29),
            RequesterId = 7, BranchId = 10, DepartmentId = 20 };
        var mineAgain = new Requisition { CompanyId = companyId, DocumentNo = "PUR-NAME-B", BusinessDate = new DateOnly(2028, 2, 28),
            RequesterId = 7, BranchId = 10, DepartmentId = 20 };
        var colleague = new Requisition { CompanyId = companyId, DocumentNo = "PUR-NAME-C", BusinessDate = new DateOnly(2028, 2, 27),
            RequesterId = 8, BranchId = 10, DepartmentId = 20 };
        var unknown = new Requisition { CompanyId = companyId, DocumentNo = "PUR-NAME-D", BusinessDate = new DateOnly(2028, 2, 26),
            RequesterId = 99, BranchId = 10, DepartmentId = 20 };
        var hidden = new Requisition { CompanyId = companyId, DocumentNo = "PUR-NAME-E", BusinessDate = new DateOnly(2028, 2, 25),
            RequesterId = 9, BranchId = 11, DepartmentId = 22 };
        var deleted = new Requisition { CompanyId = companyId, DocumentNo = "PUR-NAME-F", BusinessDate = new DateOnly(2028, 2, 24),
            RequesterId = 10, BranchId = 10, DepartmentId = 20, IsDeleted = true, DeletedAt = new DateTime(2026, 10, 19) };
        colleague.Lines.Add(new RequisitionLine { CompanyId = companyId, LineNo = 2, ItemId = 12,
            RequiredDate = new DateOnly(2028, 3, 1), Quantity = 1m });
        colleague.Lines.Add(new RequisitionLine { CompanyId = companyId, LineNo = 1, ItemId = 11,
            RequiredDate = new DateOnly(2028, 3, 1), Quantity = 1m });
        db.AddRange(mine, mineAgain, colleague, unknown, hidden, deleted);
        await db.SaveChangesAsync(Ct);
        // 99 不在 SYS（已無此用戶）：名稱保持 null，前端顯示 #ID。
        var users = new PurchaseFixedReferenceNames(users: new Dictionary<long, string>
            { [7] = "zoe", [8] = "Adam", [9] = "hidden.user", [10] = "deleted.doc" },
            items: new Dictionary<long, (string, string)> { [11] = ("M-11", "Bolt") });
        RequisitionQueryService Service(DataScope scope) => new(db, new RequisitionCompanyAccess(new FixedCompany(companyId)),
            new FixedAuthorization(new UserCompanyAuthorization(7, companyId, 10, 20, false,
                new Dictionary<string, DataScope> { ["PUR.REQUISITION.VIEW"] = scope })), users, users.Names);

        var page = await Service(DataScope.Department).ListAsync(new RequisitionQuery { Sort = "documentNo" }, Ct);
        Assert.Equal(["zoe", "zoe", "Adam", null], page.Items.Select(x => x.RequesterName));
        Assert.Equal(1, users.UserCalls);
        var colleagueDetail = await Service(DataScope.Department).GetAsync(colleague.Id, Ct);
        Assert.Equal("Adam", colleagueDetail.RequesterName);
        // 介面 3.8 明細行顯示物料代碼·名稱；12 代表已刪物料，保持 null（前端顯示 #ID）。
        Assert.Equal([(1, 11L, "M-11", "Bolt"), (2, 12L, null, null)],
            colleagueDetail.Lines.Select(x => (x.LineNo, x.ItemId, x.ItemCode, x.ItemName)));
        Assert.Null((await Service(DataScope.Department).GetAsync(unknown.Id, Ct)).RequesterName);

        var options = await Service(DataScope.Department).RequesterOptionsAsync(Ct);
        Assert.Equal([(8L, "Adam"), (7L, "zoe"), (99L, null)], options.Select(x => (x.Id, x.Name)));
        Assert.Equal([(7L, "zoe")], (await Service(DataScope.Self).RequesterOptionsAsync(Ct)).Select(x => (x.Id, x.Name)));
        Assert.Contains((await Service(DataScope.Company).RequesterOptionsAsync(Ct)), x => x.Name == "hidden.user");
        Assert.DoesNotContain((await Service(DataScope.Company).RequesterOptionsAsync(Ct)), x => x.Id == 10);
        await Assert.ThrowsAsync<ForbiddenException>(() => new RequisitionQueryService(db,
            new RequisitionCompanyAccess(new FixedCompany(companyId)),
            new FixedAuthorization(new UserCompanyAuthorization(7, companyId, 10, 20, false, new Dictionary<string, DataScope>())),
            users).RequesterOptionsAsync(Ct));
        var otherCompanyId = TestCompanies.Next();
        await using var other = Context(otherCompanyId);
        Assert.Empty(await new RequisitionQueryService(other, new RequisitionCompanyAccess(new FixedCompany(otherCompanyId)),
            new FixedAuthorization(new UserCompanyAuthorization(7, otherCompanyId, null, null, false,
                new Dictionary<string, DataScope> { ["PUR.REQUISITION.VIEW"] = DataScope.Company })), users)
            .RequesterOptionsAsync(Ct));
    }

    private sealed class FixedAuthorization(UserCompanyAuthorization? value) : ICurrentAuthorization
    {
        public Task<UserCompanyAuthorization?> GetAsync(CancellationToken cancellationToken) => Task.FromResult(value);
    }
}
