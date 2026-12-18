using System.Text;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Application;
using MyERP.Modules.Finance.Domain;
using MyERP.Shared.Errors;
using MyERP.Shared.Reporting;
using MyERP.Shared.Security;

namespace MyERP.IntegrationTests.Database;

/// <summary>
/// WU-BI-001a14 (ADR-271): saved FI AR detail manifest, first／continuation pages and frozen export over real SQL
/// (BR-FI-130／131, FI-RPT-005／006／009／013／014／015).
/// </summary>
public sealed partial class FiArDetailSourceTests
{
    private static readonly string[] Headers = Enumerable.Range(1, ArApDetailAsOfRules.ExportColumnCount)
        .Select(i => "H" + i).ToArray();

    [Fact]
    public async Task FI_RPT_006_PagesCoverTheSavedSetOnceAndStopWithoutNextToken()
    {
        var token = TestContext.Current.CancellationToken;
        await using var fx = await Fixture.CreateAsync(database, token);
        var ids = new List<long>();
        for (var i = 0; i < 5; i++)
            ids.Add((await fx.InvoiceAsync(42 + i % 2, 701 + i, Day1, 10m + i, "CNY", Now.AddMinutes(i))).Receivable.Id);
        var service = fx.Reports();

        var first = await service.ReadAsync(new FiArDetailReportQuery(Day3, null, false, 2, null), token);
        Assert.NotNull(first.NextToken);
        Assert.NotNull(first.ExportToken);
        Assert.Equal(new ArApDetailTotals(60m, 0m, 0m, 60m, 5, 5), first.Page.Totals);
        var second = await service.ReadAsync(new FiArDetailReportQuery(Day3, null, false, 2, first.NextToken), token);
        var third = await service.ReadAsync(new FiArDetailReportQuery(Day3, null, false, 2, second.NextToken), token);

        Assert.Equal((1, 2, 3), (first.Page.PageNumber, second.Page.PageNumber, third.Page.PageNumber));
        Assert.Null(third.NextToken);
        Assert.Null(second.ExportToken);
        var seen = first.Page.Rows.Concat(second.Page.Rows).Concat(third.Page.Rows).Select(x => x.PrincipalId).ToList();
        Assert.Equal(ids, seen);
        Assert.All(new[] { second, third }, p => Assert.Equal(first.Page.Totals, p.Page.Totals));
        Assert.Equal(1, await fx.Db.Set<FiReportManifestRecord>().CountAsync(x => x.CompanyId == fx.CompanyId, token));
        var saved = await fx.Db.Set<FiReportManifestRecord>().AsNoTracking().SingleAsync(x => x.CompanyId == fx.CompanyId, token);
        Assert.Equal((FiReportKind.ArDetail, 5, 2, 7L), (saved.ReportKind, saved.MemberCount, saved.PageSize, saved.CreatedBy));
        Assert.Equal(new DateTimeOffset(Now, TimeSpan.FromHours(8)) + FiArDetailReportService.ManifestTtl, saved.ExpiresAt);
    }

    [Fact]
    public async Task FI_RPT_005_BackdatedPostOnlyEntersANewManifestAndExportMatchesTheSavedSet()
    {
        var token = TestContext.Current.CancellationToken;
        await using var fx = await Fixture.CreateAsync(database, token);
        var a = await fx.InvoiceAsync(42, 801, Day1, 100m, "CNY", Now);
        await fx.InvoiceAsync(43, 802, Day2, 50m, "CNY", Now.AddMinutes(1));
        var service = fx.Reports();
        var first = await service.ReadAsync(new FiArDetailReportQuery(Day3, null, false, 1, null), token);

        await fx.CreditAsync(42, 803, Day1, a.Receivable, 40m);
        await fx.InvoiceAsync(42, 804, Day1, 7m, "CNY", Now.AddMinutes(2));

        var old = await service.ReadAsync(new FiArDetailReportQuery(Day3, null, false, 1, first.NextToken), token);
        Assert.Equal(new ArApDetailTotals(150m, 0m, 0m, 150m, 2, 2), old.Page.Totals);
        Assert.Equal(50m, Assert.Single(old.Page.Rows).OpenBase);
        Assert.Null(old.NextToken);

        var export = await service.ExportAsync(new FiArDetailReportQuery(Day3, null, false, 1, first.ExportToken),
            Headers, token);
        Assert.Equal(2, export.RowCount);
        Assert.Contains("SD/Invoice/801", export.Content);
        Assert.DoesNotContain("SD/Invoice/804", export.Content);
        // A continuation token exports the same whole manifest, not just its page.
        var viaNext = await service.ExportAsync(new FiArDetailReportQuery(Day3, null, false, 1, first.NextToken),
            Headers, token);
        Assert.Equal(export.Content, viaNext.Content);

        var fresh = await service.ReadAsync(new FiArDetailReportQuery(Day3, null, false, 1, null), token);
        Assert.Equal(new ArApDetailTotals(157m, 40m, 0m, 117m, 3, 3), fresh.Page.Totals);
        Assert.Equal(2, await fx.Db.Set<FiReportManifestRecord>().CountAsync(x => x.CompanyId == fx.CompanyId, token));
    }

    [Fact]
    public async Task FI_RPT_006_TamperChangedFilterExpiryAndRoleChangeAreRejectedBeforePaging()
    {
        var token = TestContext.Current.CancellationToken;
        await using var fx = await Fixture.CreateAsync(database, token);
        await fx.InvoiceAsync(42, 901, Day1, 10m, "CNY", Now);
        await fx.InvoiceAsync(42, 902, Day1, 20m, "CNY", Now.AddMinutes(1));
        var first = await fx.Reports().ReadAsync(new FiArDetailReportQuery(Day3, 42, true, 1, null), token);
        var next = first.NextToken!;

        var tampered = next[..^2] + (next[^2] == 'A' ? "B" : "A") + next[^1];
        var bad = await Assert.ThrowsAsync<RequestValidationException>(() =>
            fx.Reports().ReadAsync(new FiArDetailReportQuery(Day3, 42, true, 1, tampered), token));
        Assert.Contains("continuationToken", bad.Errors.Keys);
        await Assert.ThrowsAsync<RequestValidationException>(() =>
            fx.Reports().ReadAsync(new FiArDetailReportQuery(Day2, 42, true, 1, next), token));
        await Assert.ThrowsAsync<RequestValidationException>(() =>
            fx.Reports().ReadAsync(new FiArDetailReportQuery(Day3, 42, true, 2, next), token));
        await Assert.ThrowsAsync<RequestValidationException>(() =>
            fx.Reports(roleIds: [11, 12]).ReadAsync(new FiArDetailReportQuery(Day3, 42, true, 1, next), token));
        var blank = await Assert.ThrowsAsync<RequestValidationException>(() =>
            fx.Reports().ReadAsync(new FiArDetailReportQuery(Day3, 42, true, 1, " "), token));
        Assert.Contains("continuationToken", blank.Errors.Keys);

        var expired = await Assert.ThrowsAsync<ConflictException>(() =>
            fx.Reports(now: Now + FiArDetailReportService.ManifestTtl + TimeSpan.FromSeconds(1)).ReadAsync(
                new FiArDetailReportQuery(Day3, 42, true, 1, next), token));
        Assert.Equal(FiReportProblemRules.ManifestExpired, expired.ErrorCode);
        await Assert.ThrowsAsync<ConflictException>(() =>
            fx.Reports(now: Now + FiArDetailReportService.ManifestTtl + TimeSpan.FromSeconds(1)).ExportAsync(
                new FiArDetailReportQuery(Day3, 42, true, 1, first.ExportToken), Headers, token));

        // Unchanged request still continues.
        var ok = await fx.Reports().ReadAsync(new FiArDetailReportQuery(Day3, 42, true, 1, next), token);
        Assert.Equal(2, ok.Page.PageNumber);
    }

    [Fact]
    public async Task FI_RPT_009_RevokedPermissionDeniesContinuationAndExportWithoutLoading()
    {
        var token = TestContext.Current.CancellationToken;
        await using var fx = await Fixture.CreateAsync(database, token);
        await fx.InvoiceAsync(42, 1001, Day1, 10m, "CNY", Now);
        await fx.InvoiceAsync(42, 1002, Day1, 20m, "CNY", Now.AddMinutes(1));
        var first = await fx.Reports().ReadAsync(new FiArDetailReportQuery(Day3, null, false, 1, null), token);

        var revoked = fx.Reports(new Dictionary<string, DataScope>());
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            revoked.ReadAsync(new FiArDetailReportQuery(Day3, null, false, 1, first.NextToken), token));
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            revoked.ExportAsync(new FiArDetailReportQuery(Day3, null, false, 1, first.ExportToken), Headers, token));
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            fx.Reports(new Dictionary<string, DataScope> { [FiArApDetailSource.ReceivableViewPermission] = DataScope.Self })
                .ReadAsync(new FiArDetailReportQuery(Day3, null, false, 1, first.NextToken), token));
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            fx.Reports(roleIds: []).ReadAsync(new FiArDetailReportQuery(Day3, null, false, 1, null), token));
        // Another company cannot open this manifest even with a token signed for its own binding.
        var other = await Assert.ThrowsAsync<RequestValidationException>(() =>
            fx.Reports(companyId: fx.CompanyId + 100_000).ReadAsync(
                new FiArDetailReportQuery(Day3, null, false, 1, first.NextToken), token));
        Assert.Contains("continuationToken", other.Errors.Keys);
    }

    [Fact]
    public async Task FI_RPT_013_FirstPageValidatesPageSizeAndExportHeadersBeforeIo()
    {
        var token = TestContext.Current.CancellationToken;
        await using var fx = await Fixture.CreateAsync(database, token);
        await fx.InvoiceAsync(42, 1101, Day1, 10m, "CNY", Now);

        foreach (var size in new[] { 0, FiReportCursorTokenRules.MaxPageSize + 1 })
        {
            var error = await Assert.ThrowsAsync<RequestValidationException>(() =>
                fx.Reports().ReadAsync(new FiArDetailReportQuery(Day3, null, false, size, null), token));
            Assert.Contains("pageSize", error.Errors.Keys);
        }

        var hidden = await Assert.ThrowsAsync<NotFoundException>(() =>
            fx.Reports().ReadAsync(new FiArDetailReportQuery(Day3, 99, false, 10, null), token));
        Assert.Equal(FiArApDetailSource.PartnerNotFoundCode, hidden.ErrorCode);
        var missing = await Assert.ThrowsAsync<RequestValidationException>(() =>
            fx.Reports().ExportAsync(new FiArDetailReportQuery(Day3, null, false, 10, null), Headers, token));
        Assert.Contains("continuationToken", missing.Errors.Keys);
        Assert.Equal(0, await fx.Db.Set<FiReportManifestRecord>().CountAsync(x => x.CompanyId == fx.CompanyId, token));

        var empty = await fx.Reports().ReadAsync(new FiArDetailReportQuery(Day1.AddDays(-1), null, true, 10, null), token);
        Assert.Empty(empty.Page.Rows);
        Assert.Null(empty.NextToken);
        var file = await fx.Reports().ExportAsync(
            new FiArDetailReportQuery(Day1.AddDays(-1), null, true, 10, empty.ExportToken), Headers, token);
        Assert.Equal(0, file.RowCount);
        Assert.StartsWith("CompanyId,", file.Content);
        Assert.Contains("H1,H2,", file.Content);
    }

    [Fact]
    public async Task FI_RPT_015_SavedManifestIsImmutableAndReadsChangeNoFinanceRows()
    {
        var token = TestContext.Current.CancellationToken;
        await using var fx = await Fixture.CreateAsync(database, token);
        await fx.InvoiceAsync(42, 1201, Day1, 10m, "CNY", Now);
        var before = await fx.Db.Set<PostedReceivable>().AsNoTracking().SingleAsync(token);
        var first = await fx.Reports().ReadAsync(new FiArDetailReportQuery(Day3, null, false, 10, null), token);
        await fx.Reports().ExportAsync(new FiArDetailReportQuery(Day3, null, false, 10, first.ExportToken), Headers, token);

        var id = (await fx.Db.Set<FiReportManifestRecord>().AsNoTracking().SingleAsync(x => x.CompanyId == fx.CompanyId, token)).Id;
        await Assert.ThrowsAnyAsync<Exception>(() => fx.Db.Database.ExecuteSqlRawAsync(
            "UPDATE dbo.ar_report_manifest SET page_size = 3 WHERE id = {0}", [id], token));
        await Assert.ThrowsAnyAsync<Exception>(() => fx.Db.Database.ExecuteSqlRawAsync(
            "DELETE FROM dbo.ar_report_manifest WHERE id = {0}", [id], token));
        var after = await fx.Db.Set<PostedReceivable>().AsNoTracking().SingleAsync(token);
        Assert.Equal((before.Version, before.OpenBaseAmount), (after.Version, after.OpenBaseAmount));
        Assert.Empty(fx.Db.ChangeTracker.Entries());
    }

    private sealed partial class Fixture
    {
        public long CompanyId => companyId;

        public FiArDetailReportService Reports(Dictionary<string, DataScope>? permissions = null,
            long[]? roleIds = null, DateTime? now = null, long? companyId = null)
        {
            var company = companyId ?? this.companyId;
            var current = new FixedCompany(company);
            var authorization = new FixedAuthorization(new UserCompanyAuthorization(7, company, null, null, false,
                permissions ?? new Dictionary<string, DataScope>
                    { [FiArApDetailSource.ReceivableViewPermission] = DataScope.Company },
                roleIds ?? [11]));
            var clock = new FixedClock(now ?? Now);
            var source = new FiArApDetailSource(Db, current, authorization, currencies.Object, labels.Object, clock,
                suppliers.Object);
            return new FiArDetailReportService(Db, source, current, authorization, currencies.Object,
                new TestCursorKey(), clock);
        }
    }

    private sealed class TestCursorKey : IOperationalReportCursorKey
    {
        public byte[] Key { get; } = Encoding.UTF8.GetBytes("integration-test-operational-report-key-0001");
    }
}
