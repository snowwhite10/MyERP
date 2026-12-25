using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using MyERP.IntegrationTests.Database;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.Finance.Infrastructure;
using MyERP.Modules.MasterData.Domain;
using MyERP.Modules.MasterData.Infrastructure;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Modules.System.Application;
using MyERP.Modules.System.Application.Auth;
using MyERP.Modules.System.Application.Authorization;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Infrastructure.Auditing;
using MyERP.Shared.Security;

namespace MyERP.IntegrationTests;

/// <summary>BI-KPI-FI-UI-004/005/007: real SQL and authorised HTTP over FI-owned saved sets.</summary>
public sealed partial class DashboardFinanceHttpTests(TestDatabase database) : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private ApiFactory factory = null!;

    public ValueTask InitializeAsync()
    {
        factory = new ApiFactory(database);
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync() => await factory.DisposeAsync();

    [Fact]
    public async Task FI_STMT_017_HTTP_RejectsAnonymousMissingGrantAndInvalidCustomerWithoutSavingManifest()
    {
        using var http = factory.CreateClient();
        var company = await NewCompanyAsync();
        var (viewerId, token) = await CreateUserAsync(http);
        await GrantAsync(viewerId, company, "AR.STATEMENT.VIEW");
        var (biId, biToken) = await CreateUserAsync(http);
        await GrantAsync(biId, company, "BI.DASHBOARD.VIEW");
        const string path = "/api/v1/ar/customer-statement-sources";
        var body = new { customerId = 0, from = "2026-12-01", through = "2026-12-01" };

        Assert.Equal(HttpStatusCode.Unauthorized,
            (await http.PostAsJsonAsync(path, body, Ct)).StatusCode);
        await AssertProblemAsync(await PostStatementAsync(http, path, body, biToken, company),
            HttpStatusCode.Forbidden);
        var invalid = await PostStatementAsync(http, path, body, token, company);
        await AssertProblemAsync(invalid, HttpStatusCode.BadRequest);
        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = JsonContent.Create(body)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Add("X-Company-Id", company.ToString(CultureInfo.InvariantCulture));
        var repeat = await http.SendAsync(request, Ct);
        var problem = await repeat.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal("COMMON.REQUEST.VALIDATION_FAILED", problem.GetProperty("errorCode").GetString());
        Assert.True(problem.GetProperty("errors").TryGetProperty("customerId", out _));
        await using var db = new MyErpDbContext(
            new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(database.ConnectionString).Options,
            [new FiStatementManifestDbModel()], new FixedCompany(company));
        Assert.Equal(0, await db.Set<FiStatementManifestRecord>().CountAsync(x => x.CompanyId == company, Ct));
    }

    [Fact]
    public async Task FI_STMT_017_HTTP_SavedRangeConflictAndDependencyFailurePreserveManifest()
    {
        using var http = factory.CreateClient();
        var company = await NewCompanyAsync();
        var (viewerId, token) = await CreateUserAsync(http);
        await GrantAsync(viewerId, company, "AR.STATEMENT.VIEW");
        long customerId;
        await using (var db = new MyErpDbContext(
            new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(database.ConnectionString).Options,
            [new CustomerDbModel()], new FixedCompany(company)))
        {
            var customer = new Customer { CompanyId = company,
                Code = "C" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(),
                Name = "Statement customer", ReviewStatus = PartnerReviewStatus.Approved };
            db.Add(customer);
            await db.SaveChangesAsync(Ct);
            customerId = customer.Id;
        }
        const string path = "/api/v1/ar/customer-statement-sources";
        var body = new { customerId, from = "2026-12-01", through = "2026-12-01" };
        var captured = await PostStatementAsync(http, path, body, token, company);
        Assert.Equal(HttpStatusCode.OK, captured.StatusCode);
        var page = await captured.Content.ReadFromJsonAsync<JsonElement>(Ct);
        var id = page.GetProperty("manifestId").GetInt64();
        Assert.Equal(0, page.GetProperty("totalLines").GetInt32());
        Assert.Equal(0m, page.GetProperty("closing").GetDecimal());
        var readPath = $"{path}/{id}?customerId={customerId}&from=2026-12-01&through=2026-12-02";
        var conflict = await SendAsync(http, readPath, token, company);
        var problem = await AssertProblemAsync(conflict, HttpStatusCode.Conflict);
        Assert.Equal("FI.STATEMENT.MANIFEST_INVALID", problem.GetProperty("errorCode").GetString());

        var labels = new Mock<ICustomerLabels>();
        labels.Setup(x => x.GetLabelsAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Injected customer lookup failure"));
        using var brokenFactory = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ICustomerLabels>();
            services.AddScoped(_ => labels.Object);
        }));
        using var brokenHttp = brokenFactory.CreateClient();
        var (brokenViewerId, brokenToken) = await CreateUserAsync(brokenHttp);
        await GrantAsync(brokenViewerId, company, "AR.STATEMENT.VIEW");
        var failure = await PostStatementAsync(brokenHttp, path, body, brokenToken, company);
        var failureProblem = await AssertProblemAsync(failure, HttpStatusCode.InternalServerError);
        Assert.Equal("COMMON.SERVER.INTERNAL_ERROR", failureProblem.GetProperty("errorCode").GetString());
        await using (var evidence = new MyErpDbContext(
            new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(database.ConnectionString).Options,
            [new GlPeriodDbModel(), new GlJournalDbModel()], new FixedCompany(company)))
        {
            var day = new DateOnly(2026, 12, 1);
            var now = day.ToDateTime(TimeOnly.MinValue);
            var period = new GlPeriod { CompanyId = company, StartDate = day, EndDate = day,
                CreatedAt = now, CreatedBy = viewerId, Version = 1 };
            evidence.Add(period);
            await evidence.SaveChangesAsync(Ct);
            var key = new GlSourceKey { CompanyId = company, SourceModule = "SD",
                SourceType = "Invoice", SourceId = 9001, SourceVersion = 1, Fingerprint = "missing-fi",
                CreatedAt = now, CreatedBy = viewerId, Version = 1 };
            evidence.Add(key);
            await evidence.SaveChangesAsync(Ct);
            evidence.Add(new GlJournal { CompanyId = company, PeriodId = period.Id, SourceKeyId = key.Id,
                BusinessDate = day, BaseCurrency = "TWD", TotalDebit = 1m, TotalCredit = 1m,
                CreatedAt = now, CreatedBy = viewerId, Version = 1 });
            await evidence.SaveChangesAsync(Ct);
        }
        var incomplete = await PostStatementAsync(http, path, body, token, company);
        var incompleteProblem = await AssertProblemAsync(incomplete, HttpStatusCode.UnprocessableEntity);
        Assert.Equal("FI.STATEMENT.SOURCE_INCOMPLETE", incompleteProblem.GetProperty("errorCode").GetString());
        await using var verify = new MyErpDbContext(
            new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(database.ConnectionString).Options,
            [new FiStatementManifestDbModel()], new FixedCompany(company));
        Assert.Equal(1, await verify.Set<FiStatementManifestRecord>().CountAsync(x => x.CompanyId == company, Ct));
    }

    [Fact]
    public async Task FI_STMT_017_HTTP_OpenApiAndSavedReadRecheckActorGrantAndInput()
    {
        using var http = factory.CreateClient();
        const string path = "/api/v1/ar/customer-statement-sources";
        using var openApi = await http.GetAsync("/openapi/v1.json", Ct);
        Assert.Equal(HttpStatusCode.OK, openApi.StatusCode);
        var routes = (await openApi.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("paths");
        var capture = routes.GetProperty(path).GetProperty("post");
        var read = routes.GetProperty(path + "/{manifestId}").GetProperty("get");
        foreach (var route in new[] { capture, read })
        {
            var responses = route.GetProperty("responses");
            foreach (var status in new[] { "200", "400", "401", "403", "404", "409", "422", "500" })
                Assert.True(responses.TryGetProperty(status, out _), $"Missing {status} response in OpenAPI");
        }

        var company = await NewCompanyAsync();
        var otherCompany = await NewCompanyAsync();
        var (viewerId, token) = await CreateUserAsync(http);
        await GrantAsync(viewerId, company, "AR.STATEMENT.VIEW");
        var (otherId, otherToken) = await CreateUserAsync(http);
        await GrantAsync(otherId, company, "AR.STATEMENT.VIEW");
        long customerId;
        await using (var db = new MyErpDbContext(
            new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(database.ConnectionString).Options,
            [new CustomerDbModel()], new FixedCompany(company)))
        {
            var customer = new Customer { CompanyId = company,
                Code = "C" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(),
                Name = "Saved statement customer", ReviewStatus = PartnerReviewStatus.Approved };
            db.Add(customer);
            await db.SaveChangesAsync(Ct);
            customerId = customer.Id;
        }
        var response = await PostStatementAsync(http, path,
            new { customerId, from = "2026-12-01", through = "2026-12-01" }, token, company);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        var id = saved.GetProperty("manifestId").GetInt64();
        var readPath = $"{path}/{id}?customerId={customerId}&from=2026-12-01&through=2026-12-01";
        Assert.Equal(saved.GetRawText(), (await ReadAsync(http, readPath, token, company)).GetRawText());
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync(readPath, Ct)).StatusCode);
        await AssertProblemAsync(await SendAsync(http, readPath, token, otherCompany), HttpStatusCode.Forbidden);
        var wrongActor = await AssertProblemAsync(await SendAsync(http, readPath, otherToken, company),
            HttpStatusCode.Conflict);
        Assert.Equal("FI.STATEMENT.MANIFEST_INVALID", wrongActor.GetProperty("errorCode").GetString());
        var invalid = await AssertProblemAsync(await SendAsync(http, readPath + "&pageSize=201", token, company),
            HttpStatusCode.BadRequest);
        Assert.Equal("COMMON.REQUEST.VALIDATION_FAILED", invalid.GetProperty("errorCode").GetString());
        Assert.True(invalid.GetProperty("errors").TryGetProperty("pageSize", out _));
        var missing = await AssertProblemAsync(await SendAsync(http,
            $"{path}/{id}?customerId={customerId + 1}&from=2026-12-01&through=2026-12-01", token, company),
            HttpStatusCode.NotFound);
        Assert.Equal("FI.STATEMENT.CUSTOMER_NOT_FOUND", missing.GetProperty("errorCode").GetString());
        await GrantAsync(viewerId, company, "BI.DASHBOARD.VIEW");
        await AssertProblemAsync(await SendAsync(http, readPath, token, company), HttpStatusCode.Forbidden);
        await using var verify = new MyErpDbContext(
            new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(database.ConnectionString).Options,
            [new FiStatementManifestDbModel()], new FixedCompany(company));
        Assert.Equal(1, await verify.Set<FiStatementManifestRecord>().CountAsync(x => x.CompanyId == company, Ct));
    }

    [Fact]
    public async Task FI_STMT_008_HTTP_PostedSourceRemainsFixedAcrossReadsAndScopeChanges()
    {
        using var http = factory.CreateClient();
        var company = await NewCompanyAsync();
        var (viewerId, token) = await CreateUserAsync(http);
        await GrantAsync(viewerId, company, "AR.STATEMENT.VIEW");
        long customerId;
        await using (var db = new MyErpDbContext(
            new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(database.ConnectionString).Options,
            [new CustomerDbModel()], new FixedCompany(company)))
        {
            var customer = new Customer { CompanyId = company,
                Code = "C" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(),
                Name = "Posted statement customer", ReviewStatus = PartnerReviewStatus.Approved };
            db.Add(customer);
            await db.SaveChangesAsync(Ct);
            customerId = customer.Id;
        }
        await AddPostedStatementInvoiceAsync(company, customerId, 9101, 100m, viewerId);
        const string path = "/api/v1/ar/customer-statement-sources";
        var body = new { customerId, from = "2026-12-01", through = "2026-12-01" };
        var captured = await PostStatementAsync(http, path, body, token, company);
        Assert.Equal(HttpStatusCode.OK, captured.StatusCode);
        var first = await captured.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(1, first.GetProperty("totalLines").GetInt32());
        Assert.Equal(100m, first.GetProperty("closing").GetDecimal());
        var readPath = $"{path}/{first.GetProperty("manifestId").GetInt64()}?customerId={customerId}&from=2026-12-01&through=2026-12-01";

        await AddPostedStatementInvoiceAsync(company, customerId, 9102, 25m, viewerId);
        Assert.Equal(first.GetRawText(), (await ReadAsync(http, readPath, token, company)).GetRawText());
        var fresh = await PostStatementAsync(http, path, body, token, company);
        Assert.Equal(HttpStatusCode.OK, fresh.StatusCode);
        var second = await fresh.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(2, second.GetProperty("totalLines").GetInt32());
        Assert.Equal(125m, second.GetProperty("closing").GetDecimal());

        // Reassigning the same permission changes the saved role identity, even if its scope is still Company.
        await GrantAsync(viewerId, company, "AR.STATEMENT.VIEW");
        var changedRole = await AssertProblemAsync(await SendAsync(http, readPath, token, company),
            HttpStatusCode.Conflict);
        Assert.Equal("FI.STATEMENT.MANIFEST_INVALID", changedRole.GetProperty("errorCode").GetString());
        await GrantStatementScopeAsync(viewerId, company, DataScope.Self);
        var narrowed = await AssertProblemAsync(await SendAsync(http, readPath, token, company),
            HttpStatusCode.Forbidden);
        Assert.Equal("COMMON.PERMISSION.DENIED", narrowed.GetProperty("errorCode").GetString());
        await using var verify = new MyErpDbContext(
            new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(database.ConnectionString).Options,
            [new FiStatementManifestDbModel()], new FixedCompany(company));
        Assert.Equal(2, await verify.Set<FiStatementManifestRecord>().CountAsync(x => x.CompanyId == company, Ct));
    }

    private async Task AddPostedStatementInvoiceAsync(long company, long customerId, long sourceId,
        decimal amount, long actorId)
    {
        await using var db = EvidenceContext(company);
        var day = new DateOnly(2026, 12, 1);
        var now = day.ToDateTime(new TimeOnly(12, 0));
        var period = await db.Set<GlPeriod>().SingleOrDefaultAsync(x => x.CompanyId == company, Ct);
        if (period is null)
        {
            period = new GlPeriod { CompanyId = company, StartDate = day, EndDate = day,
                CreatedAt = now, CreatedBy = actorId, Version = 1 };
            db.Set<GlPeriod>().Add(period);
        }
        if (!await db.Set<CreditKey>().AnyAsync(x => x.CustomerId == customerId, Ct))
            db.Set<CreditKey>().Add(new CreditKey { CompanyId = company, CustomerId = customerId,
                CreatedAt = now, CreatedBy = actorId, Version = 1 });
        await db.SaveChangesAsync(Ct);
        var key = new GlSourceKey { CompanyId = company, SourceModule = "SD", SourceType = "Invoice",
            SourceId = sourceId, SourceVersion = 1, Fingerprint = $"statement-{sourceId}",
            CreatedAt = now, CreatedBy = actorId, Version = 1 };
        db.Set<GlSourceKey>().Add(key);
        await db.SaveChangesAsync(Ct);
        var journal = new GlJournal { CompanyId = company, PeriodId = period.Id, SourceKeyId = key.Id,
            BusinessDate = day, BaseCurrency = "TWD", TotalDebit = amount, TotalCredit = amount,
            CreatedAt = now, CreatedBy = actorId, Version = 1 };
        db.Set<GlJournal>().Add(journal);
        await db.SaveChangesAsync(Ct);
        db.Set<SalesSource>().Add(new SalesSource { CompanyId = company, CustomerId = customerId,
            SourceType = SalesSourceType.Invoice, SourceId = sourceId, SourceVersion = 1,
            Fingerprint = key.Fingerprint, GlJournalId = journal.Id, BusinessDate = day,
            Currency = "TWD", BaseCurrency = "TWD", ExchangeRate = 1m,
            NetAmount = amount, GrossAmount = amount, BaseNetAmount = amount,
            BaseGrossAmount = amount, CreatedAt = now, CreatedBy = actorId, Version = 1 });
        db.Set<PostedReceivable>().Add(new PostedReceivable { CompanyId = company, CustomerId = customerId,
            SourceType = "Invoice", SourceId = sourceId, BaseCurrency = "TWD",
            OriginalBaseAmount = amount, OpenBaseAmount = amount, PostingDate = day,
            CreatedAt = now, CreatedBy = actorId, Version = 1 });
        await db.SaveChangesAsync(Ct);
    }

    private async Task GrantStatementScopeAsync(long userId, long company, DataScope scope)
    {
        await using var serviceScope = factory.Services.CreateAsyncScope();
        var roles = serviceScope.ServiceProvider.GetRequiredService<RoleService>();
        var role = (await roles.CreateAsync(new RoleInput("R" + Guid.NewGuid().ToString("N")[..12],
            "Statement scope", null, scope, false, ["AR.STATEMENT.VIEW"]), Ct)).Id;
        await roles.AssignAsync(userId, company, new UserCompanyAssignment(null, null, false, true, [role]), Ct);
    }

    private static Task<HttpResponseMessage> PostStatementAsync(HttpClient client, string path,
        object body, string token, long companyId)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = JsonContent.Create(body)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Add("X-Company-Id", companyId.ToString(CultureInfo.InvariantCulture));
        return client.SendAsync(request, Ct);
    }

    [Fact]
    public async Task BI_KPI_FI_HTTP_001_RequiresBothGrantsAndRereadsSavedEmptySetsWithoutWriting()
    {
        using var http = factory.CreateClient();
        var company = await NewCompanyAsync();
        var other = await NewCompanyAsync();
        var (viewerId, viewerToken) = await CreateUserAsync(http);
        var (biOnlyId, biOnlyToken) = await CreateUserAsync(http);
        var (fiOnlyId, fiOnlyToken) = await CreateUserAsync(http);
        await GrantAsync(viewerId, company, "BI.DASHBOARD.VIEW", "AR.REVENUE.VIEW", "AR.OPEN_REPORT.VIEW");
        await GrantAsync(biOnlyId, company, "BI.DASHBOARD.VIEW");
        await GrantAsync(fiOnlyId, company, "AR.REVENUE.VIEW", "AR.OPEN_REPORT.VIEW");
        const string revenue = "/api/v1/bi/dashboard/revenue?from=2026-12-01&through=2026-12-03";
        const string openAr = "/api/v1/bi/dashboard/open-ar?asOf=2026-12-03";
        foreach (var path in new[] { revenue, openAr })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync(path, Ct)).StatusCode);
            await AssertProblemAsync(await SendAsync(http, path, biOnlyToken, company), HttpStatusCode.Forbidden);
            await AssertProblemAsync(await SendAsync(http, path, fiOnlyToken, company), HttpStatusCode.Forbidden);
            await AssertProblemAsync(await SendAsync(http, path, viewerToken, other), HttpStatusCode.Forbidden);
        }

        var revenueCard = await ReadAsync(http, revenue, viewerToken, company);
        var arCard = await ReadAsync(http, openAr, viewerToken, company);
        Assert.Equal("revenue", revenueCard.GetProperty("key").GetString());
        Assert.Equal("openAr", arCard.GetProperty("key").GetString());
        foreach (var card in new[] { revenueCard, arCard })
        {
            Assert.Equal("0", card.GetProperty("amount").GetString());
            Assert.Equal(0, card.GetProperty("sourceCount").GetInt32());
            Assert.False(string.IsNullOrWhiteSpace(card.GetProperty("currency").GetString()));
            Assert.True(card.GetProperty("manifestId").GetInt64() > 0);
        }
        var revenueId = revenueCard.GetProperty("manifestId").GetInt64();
        var arId = arCard.GetProperty("manifestId").GetInt64();
        await using (var db = Context(company))
        {
            Assert.Equal(1, await db.Set<FiRevenueManifestRecord>().CountAsync(x => x.Id == revenueId, Ct));
            Assert.Equal(1, await db.Set<FiOpenArManifestRecord>().CountAsync(x => x.Id == arId, Ct));
        }
        var revenueRead = await ReadAsync(http, revenue + $"&manifestId={revenueId}", viewerToken, company);
        var arRead = await ReadAsync(http, openAr + $"&manifestId={arId}", viewerToken, company);
        Assert.Equal(revenueCard.GetRawText(), revenueRead.GetRawText());
        Assert.Equal(arCard.GetRawText(), arRead.GetRawText());
        await using (var db = Context(company))
        {
            Assert.Equal(1, await db.Set<FiRevenueManifestRecord>().CountAsync(x => x.CompanyId == company, Ct));
            Assert.Equal(1, await db.Set<FiOpenArManifestRecord>().CountAsync(x => x.CompanyId == company, Ct));
        }

        await AssertProblemAsync(await SendAsync(http, revenue.Replace("through=2026-12-03", "through=2026-12-04") + $"&manifestId={revenueId}", viewerToken, company),
            HttpStatusCode.Conflict);
        await AssertProblemAsync(await SendAsync(http, openAr.Replace("asOf=2026-12-03", "asOf=2026-12-04") + $"&manifestId={arId}", viewerToken, company),
            HttpStatusCode.Conflict);
        await GrantAsync(viewerId, company, "BI.DASHBOARD.VIEW");
        await AssertProblemAsync(await SendAsync(http, revenue + $"&manifestId={revenueId}", viewerToken, company),
            HttpStatusCode.Forbidden);
        await AssertProblemAsync(await SendAsync(http, openAr + $"&manifestId={arId}", viewerToken, company),
            HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task BI_KPI_FI_HTTP_002_SavedPostedAmountsSurviveBackdatedWriteAndReadDoesNotChangeEvidence()
    {
        using var http = factory.CreateClient();
        var company = await NewCompanyAsync();
        var (viewerId, token) = await CreateUserAsync(http);
        await GrantAsync(viewerId, company, "BI.DASHBOARD.VIEW", "AR.REVENUE.VIEW", "AR.OPEN_REPORT.VIEW");
        var day = new DateOnly(2026, 12, 2);
        var now = new DateTime(2026, 12, 2, 16, 0, 0);
        long sourceId;
        long journalId;
        await using (var db = EvidenceContext(company))
        {
            var period = new GlPeriod { CompanyId = company, StartDate = day, EndDate = day,
                CreatedAt = now, CreatedBy = viewerId, Version = 1 };
            db.Set<GlPeriod>().Add(period);
            db.Set<CreditKey>().Add(new CreditKey { CompanyId = company, CustomerId = 42,
                CreatedAt = now, CreatedBy = viewerId, Version = 1 });
            await db.SaveChangesAsync(Ct);
            var key = new GlSourceKey { CompanyId = company, SourceModule = "SD", SourceType = "Invoice",
                SourceId = 101, SourceVersion = 1, Fingerprint = "invoice101", CreatedAt = now,
                CreatedBy = viewerId, Version = 1 };
            db.Set<GlSourceKey>().Add(key);
            await db.SaveChangesAsync(Ct);
            var journal = new GlJournal { CompanyId = company, PeriodId = period.Id, SourceKeyId = key.Id,
                BusinessDate = day, BaseCurrency = "TWD", TotalDebit = 105.25m, TotalCredit = 105.25m,
                CreatedAt = now, CreatedBy = viewerId, Version = 1 };
            db.Set<GlJournal>().Add(journal);
            await db.SaveChangesAsync(Ct);
            var source = new SalesSource { CompanyId = company, CustomerId = 42,
                SourceType = SalesSourceType.Invoice, SourceId = 101, SourceVersion = 1,
                Fingerprint = "invoice101", GlJournalId = journal.Id, BusinessDate = day,
                Currency = "TWD", BaseCurrency = "TWD", ExchangeRate = 1m,
                NetAmount = 100.25m, TaxAmount = 5m, GrossAmount = 105.25m,
                BaseNetAmount = 100.25m, BaseTaxAmount = 5m, BaseGrossAmount = 105.25m,
                CreatedAt = now, CreatedBy = viewerId, Version = 1 };
            db.Set<SalesSource>().Add(source);
            db.Set<PostedReceivable>().Add(new PostedReceivable { CompanyId = company, CustomerId = 42,
                SourceType = "Invoice", SourceId = 101, BaseCurrency = "TWD",
                OriginalBaseAmount = 105.25m, OpenBaseAmount = 105.25m, PostingDate = day,
                CreatedAt = now, CreatedBy = viewerId, Version = 1 });
            await db.SaveChangesAsync(Ct);
            sourceId = source.Id;
            journalId = journal.Id;
        }
        const string revenue = "/api/v1/bi/dashboard/revenue?from=2026-12-02&through=2026-12-02";
        const string openAr = "/api/v1/bi/dashboard/open-ar?asOf=2026-12-02";
        var revenueCard = await ReadAsync(http, revenue, token, company);
        var arCard = await ReadAsync(http, openAr, token, company);
        Assert.Equal("100.2500", revenueCard.GetProperty("amount").GetString());
        Assert.Equal("105.2500", arCard.GetProperty("amount").GetString());
        Assert.Equal("TWD", revenueCard.GetProperty("currency").GetString());
        Assert.Equal(1, arCard.GetProperty("sourceCount").GetInt32());

        await using (var db = EvidenceContext(company))
        {
            var periodId = await db.Set<GlPeriod>().Select(x => x.Id).SingleAsync(Ct);
            var key = new GlSourceKey { CompanyId = company, SourceModule = "SD", SourceType = "Invoice",
                SourceId = 102, SourceVersion = 1, Fingerprint = "invoice102", CreatedAt = now,
                CreatedBy = viewerId, Version = 1 };
            db.Set<GlSourceKey>().Add(key);
            await db.SaveChangesAsync(Ct);
            var journal = new GlJournal { CompanyId = company, PeriodId = periodId, SourceKeyId = key.Id,
                BusinessDate = day, BaseCurrency = "TWD", TotalDebit = 50m, TotalCredit = 50m,
                CreatedAt = now, CreatedBy = viewerId, Version = 1 };
            db.Set<GlJournal>().Add(journal);
            await db.SaveChangesAsync(Ct);
            db.Set<SalesSource>().Add(new SalesSource { CompanyId = company, CustomerId = 42,
                SourceType = SalesSourceType.Invoice, SourceId = 102, SourceVersion = 1,
                Fingerprint = "invoice102", GlJournalId = journal.Id, BusinessDate = day,
                Currency = "TWD", BaseCurrency = "TWD", ExchangeRate = 1m,
                NetAmount = 50m, TaxAmount = 0m, GrossAmount = 50m,
                BaseNetAmount = 50m, BaseTaxAmount = 0m, BaseGrossAmount = 50m,
                CreatedAt = now, CreatedBy = viewerId, Version = 1 });
            db.Set<PostedReceivable>().Add(new PostedReceivable { CompanyId = company, CustomerId = 42,
                SourceType = "Invoice", SourceId = 102, BaseCurrency = "TWD",
                OriginalBaseAmount = 50m, OpenBaseAmount = 50m, PostingDate = day,
                CreatedAt = now, CreatedBy = viewerId, Version = 1 });
            await db.SaveChangesAsync(Ct);
        }
        var revenueId = revenueCard.GetProperty("manifestId").GetInt64();
        var arId = arCard.GetProperty("manifestId").GetInt64();
        Assert.Equal("150.2500", (await ReadAsync(http, revenue, token, company)).GetProperty("amount").GetString());
        Assert.Equal("155.2500", (await ReadAsync(http, openAr, token, company)).GetProperty("amount").GetString());
        int auditBefore;
        await using (var db = EvidenceContext(company))
            auditBefore = await db.Set<AuditLogEntry>().CountAsync(x => x.CompanyId == company, Ct);
        Assert.Equal(revenueCard.GetRawText(), (await ReadAsync(http, revenue + $"&manifestId={revenueId}", token, company)).GetRawText());
        Assert.Equal(arCard.GetRawText(), (await ReadAsync(http, openAr + $"&manifestId={arId}", token, company)).GetRawText());
        await using (var db = EvidenceContext(company))
        {
            Assert.Equal(100.25m, (await db.Set<SalesSource>().AsNoTracking().SingleAsync(x => x.Id == sourceId, Ct)).BaseNetAmount);
            Assert.Equal(1, (await db.Set<SalesSource>().AsNoTracking().SingleAsync(x => x.Id == sourceId, Ct)).Version);
            Assert.Equal(1, (await db.Set<GlJournal>().AsNoTracking().SingleAsync(x => x.Id == journalId, Ct)).Version);
            Assert.Equal(1, await db.Set<PostedReceivable>().CountAsync(x => x.SourceId == 101, Ct));
            Assert.Equal(2, await db.Set<FiRevenueManifestRecord>().CountAsync(x => x.CompanyId == company, Ct));
            Assert.Equal(2, await db.Set<FiOpenArManifestRecord>().CountAsync(x => x.CompanyId == company, Ct));
            Assert.Equal(auditBefore, await db.Set<AuditLogEntry>().CountAsync(x => x.CompanyId == company, Ct));
        }
    }

    [Fact]
    public async Task FI_STMT_002_012_017_HTTP_SupplierStatementSourceCapturesPostedPayableUnderApGrant()
    {
        using var http = factory.CreateClient();
        var company = await NewCompanyAsync();
        var (apId, apToken) = await CreateUserAsync(http);
        await GrantAsync(apId, company, "AP.STATEMENT.VIEW");
        var (arId, arToken) = await CreateUserAsync(http);
        await GrantAsync(arId, company, "AR.STATEMENT.VIEW");
        long supplierId;
        await using (var db = new MyErpDbContext(
            new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(database.ConnectionString).Options,
            [new SupplierDbModel()], new FixedCompany(company)))
        {
            var supplier = new Supplier { CompanyId = company,
                Code = "S" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(),
                Name = "Statement supplier", ReviewStatus = PartnerReviewStatus.Approved };
            db.Add(supplier);
            await db.SaveChangesAsync(Ct);
            supplierId = supplier.Id;
        }
        await using (var evidence = new MyErpDbContext(
            new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(database.ConnectionString).Options,
            [new PurchaseSourceDbModel(), new GlPeriodDbModel(), new GlJournalDbModel()], new FixedCompany(company)))
        {
            var day = new DateOnly(2026, 12, 1);
            var now = day.ToDateTime(new TimeOnly(12, 0));
            var period = new GlPeriod { CompanyId = company, StartDate = day, EndDate = day,
                CreatedAt = now, CreatedBy = apId, Version = 1 };
            evidence.Add(period);
            var key = new GlSourceKey { CompanyId = company, SourceModule = "PUR", SourceType = "PurchaseInvoice",
                SourceId = 9101, SourceVersion = 1, Fingerprint = "ap-statement-9101",
                CreatedAt = now, CreatedBy = apId, Version = 1 };
            evidence.Add(key);
            await evidence.SaveChangesAsync(Ct);
            var journal = new GlJournal { CompanyId = company, PeriodId = period.Id, SourceKeyId = key.Id,
                BusinessDate = day, BaseCurrency = "TWD", TotalDebit = 100m, TotalCredit = 100m,
                CreatedAt = now, CreatedBy = apId, Version = 1 };
            evidence.Add(journal);
            await evidence.SaveChangesAsync(Ct);
            var source = new PurchaseSource { CompanyId = company, SupplierId = supplierId,
                SourceType = PurchaseSourceType.PurchaseInvoice, SourceId = 9101, SourceVersion = 1,
                Fingerprint = key.Fingerprint, GlJournalId = journal.Id, BusinessDate = day,
                Currency = "TWD", BaseCurrency = "TWD", ExchangeRate = 1m, NetAmount = 100m,
                GrossAmount = 100m, BaseNetAmount = 100m, BaseGrossAmount = 100m,
                CreatedAt = now, CreatedBy = apId, Version = 1 };
            evidence.Add(source);
            await evidence.SaveChangesAsync(Ct);
            evidence.Add(new PostedPayable { CompanyId = company, SupplierId = supplierId,
                PurchaseSourceId = source.Id, PostingDate = day, Currency = "TWD", BaseCurrency = "TWD",
                OriginalAmount = 100m, OpenAmount = 100m, OriginalBaseAmount = 100m, OpenBaseAmount = 100m,
                CreatedAt = now, CreatedBy = apId, Version = 1 });
            await evidence.SaveChangesAsync(Ct);
        }
        const string path = "/api/v1/ap/supplier-statement-sources";
        var body = new { supplierId, from = "2026-12-01", through = "2026-12-31" };

        Assert.Equal(HttpStatusCode.Unauthorized, (await http.PostAsJsonAsync(path, body, Ct)).StatusCode);
        var denied = await AssertProblemAsync(await PostStatementAsync(http, path, body, arToken, company),
            HttpStatusCode.Forbidden);
        Assert.Equal("COMMON.PERMISSION.DENIED", denied.GetProperty("errorCode").GetString());
        var invalid = await AssertProblemAsync(await PostStatementAsync(http, path,
            new { supplierId = 0, from = "2026-12-01", through = "2026-12-31" }, apToken, company),
            HttpStatusCode.BadRequest);
        Assert.True(invalid.GetProperty("errors").TryGetProperty("supplierId", out _));
        var missing = await AssertProblemAsync(await PostStatementAsync(http, path,
            new { supplierId = supplierId + 100000, from = "2026-12-01", through = "2026-12-31" }, apToken, company),
            HttpStatusCode.NotFound);
        Assert.Equal("FI.STATEMENT.SUPPLIER_NOT_FOUND", missing.GetProperty("errorCode").GetString());

        var captured = await PostStatementAsync(http, path, body, apToken, company);
        Assert.Equal(HttpStatusCode.OK, captured.StatusCode);
        var page = await captured.Content.ReadFromJsonAsync<JsonElement>(Ct);
        var id = page.GetProperty("manifestId").GetInt64();
        Assert.Equal(100m, page.GetProperty("closing").GetDecimal());
        Assert.Equal(100m, page.GetProperty("charges").GetDecimal());
        Assert.Equal(0m, page.GetProperty("allocations").GetDecimal());
        var line = Assert.Single(page.GetProperty("lines").EnumerateArray());
        Assert.Equal("Charge", line.GetProperty("movementKind").GetString());
        Assert.Equal("PUR", line.GetProperty("sourceModule").GetString());
        Assert.Equal(9101, line.GetProperty("sourceId").GetInt64());

        var reread = await ReadAsync(http,
            $"{path}/{id}?supplierId={supplierId}&from=2026-12-01&through=2026-12-31", apToken, company);
        Assert.Equal(100m, reread.GetProperty("closing").GetDecimal());
        Assert.Equal(1, reread.GetProperty("totalLines").GetInt32());
        var otherActor = await AssertProblemAsync(await SendAsync(http,
            $"{path}/{id}?supplierId={supplierId}&from=2026-12-01&through=2026-12-31", arToken, company),
            HttpStatusCode.Forbidden);
        Assert.Equal("COMMON.PERMISSION.DENIED", otherActor.GetProperty("errorCode").GetString());
        await using var verify = new MyErpDbContext(
            new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(database.ConnectionString).Options,
            [new FiStatementManifestDbModel()], new FixedCompany(company));
        var saved = await verify.Set<FiStatementManifestRecord>().AsNoTracking()
            .Where(x => x.CompanyId == company).ToArrayAsync(Ct);
        Assert.Equal(FiStatementPartnerKind.Supplier, Assert.Single(saved).PartnerKind);
    }

    [Fact]
    public async Task BI_STMT_HTTP_001_ClientStatementRequiresBiAndFiGrantsAndExportsTheViewedManifest()
    {
        using var http = factory.CreateClient();
        var company = await NewCompanyAsync();
        var other = await NewCompanyAsync();
        var (viewerId, token) = await CreateUserAsync(http);
        await GrantAsync(viewerId, company, "BI.CLIENT_STATEMENT.VIEW", "BI.CLIENT_STATEMENT.EXPORT",
            "AR.STATEMENT.VIEW");
        var (biOnlyId, biOnlyToken) = await CreateUserAsync(http);
        await GrantAsync(biOnlyId, company, "BI.CLIENT_STATEMENT.VIEW", "BI.CLIENT_STATEMENT.EXPORT");
        var (fiOnlyId, fiOnlyToken) = await CreateUserAsync(http);
        await GrantAsync(fiOnlyId, company, "AR.STATEMENT.VIEW");
        var (noExportId, noExportToken) = await CreateUserAsync(http);
        await GrantAsync(noExportId, company, "BI.CLIENT_STATEMENT.VIEW", "AR.STATEMENT.VIEW");
        long customerId;
        await using (var db = new MyErpDbContext(
            new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(database.ConnectionString).Options,
            [new CustomerDbModel()], new FixedCompany(company)))
        {
            var customer = new Customer { CompanyId = company,
                Code = "C" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(),
                Name = "BI statement customer", ReviewStatus = PartnerReviewStatus.Approved };
            db.Add(customer);
            await db.SaveChangesAsync(Ct);
            customerId = customer.Id;
        }
        await AddPostedStatementInvoiceAsync(company, customerId, 9301, 25m, viewerId);
        var path = $"/api/v1/bi/reports/client-statement?customerId={customerId}&from=2026-12-01&through=2026-12-31";

        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync(path, Ct)).StatusCode);
        await AssertProblemAsync(await SendAsync(http, path, biOnlyToken, company), HttpStatusCode.Forbidden);
        await AssertProblemAsync(await SendAsync(http, path, fiOnlyToken, company), HttpStatusCode.Forbidden);
        await AssertProblemAsync(await SendAsync(http, path, token, other), HttpStatusCode.Forbidden);
        var invalid = await AssertProblemAsync(await SendAsync(http, path + "&pageSize=201", token, company),
            HttpStatusCode.BadRequest);
        Assert.Equal("COMMON.REQUEST.VALIDATION_FAILED", invalid.GetProperty("errorCode").GetString());

        var page = await ReadAsync(http, path, token, company);
        var id = page.GetProperty("manifestId").GetInt64();
        Assert.Equal(25m, page.GetProperty("closing").GetDecimal());
        var line = Assert.Single(page.GetProperty("lines").EnumerateArray());
        Assert.Equal(9301, line.GetProperty("sourceId").GetInt64());
        Assert.Equal(page.GetRawText(), (await ReadAsync(http, path + $"&manifestId={id}", token, company)).GetRawText());
        var changed = await AssertProblemAsync(await SendAsync(http,
            path.Replace("through=2026-12-31", "through=2026-12-30") + $"&manifestId={id}", token, company),
            HttpStatusCode.Conflict);
        Assert.Equal("FI.STATEMENT.MANIFEST_INVALID", changed.GetProperty("errorCode").GetString());

        var export = path.Replace("client-statement?", "client-statement/export?") + $"&manifestId={id}";
        await AssertProblemAsync(await SendAsync(http, export, noExportToken, company), HttpStatusCode.Forbidden);
        await AssertProblemAsync(await SendAsync(http, export.Replace($"&manifestId={id}", ""), token, company),
            HttpStatusCode.BadRequest);
        using var stale = await SendAsync(http, export.Replace("through=2026-12-31", "through=2026-12-30"),
            token, company);
        var staleProblem = await AssertProblemAsync(stale, HttpStatusCode.Conflict);
        Assert.Equal("FI.STATEMENT.MANIFEST_INVALID", staleProblem.GetProperty("errorCode").GetString());
        Assert.NotEqual("text/csv", stale.Content.Headers.ContentType?.MediaType);
        using var file = await SendAsync(http, export, token, company);
        Assert.Equal(HttpStatusCode.OK, file.StatusCode);
        Assert.Equal("text/csv", file.Content.Headers.ContentType?.MediaType);
        Assert.Equal(id.ToString(CultureInfo.InvariantCulture),
            Assert.Single(file.Headers.GetValues("X-Statement-Manifest-Id")));
        var rows = (await file.Content.ReadAsStringAsync(Ct)).TrimStart('﻿')
            .Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(4, rows.Length);
        // No Accept-Language: zh-Hant (MASTER_PROMPT 9.1, ADR-262).
        Assert.Equal("zh-Hant", Assert.Single(file.Content.Headers.ContentLanguage));
        Assert.StartsWith("列類型,日期,", rows[0]);
        Assert.StartsWith("期初餘額,2026-12-01,", rows[1]);
        Assert.StartsWith("異動,2026-12-01,", rows[2]);
        Assert.Contains(",應收,SD,9301,", rows[2]);
        Assert.StartsWith("期末餘額,2026-12-31,", rows[3]);
        Assert.Equal(25m, decimal.Parse(rows[3].Split(',')[9], CultureInfo.InvariantCulture));
        foreach (var (accept, header, opening, movement, closing) in new[]
                 {
                     ("zh-CN", "行类型,日期,", "期初余额,", "变动,2026-12-01,", "期末余额,"),
                     ("en-US,en;q=0.9", "Row type,Date,", "Opening balance,", "Movement,2026-12-01,", "Closing balance,"),
                 })
        {
            using var localized = await SendAsync(http, export, token, company, accept);
            Assert.Equal(HttpStatusCode.OK, localized.StatusCode);
            var localizedRows = (await localized.Content.ReadAsStringAsync(Ct)).TrimStart('﻿')
                .Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal(4, localizedRows.Length);
            Assert.StartsWith(header, localizedRows[0]);
            Assert.StartsWith(opening, localizedRows[1]);
            Assert.StartsWith(movement, localizedRows[2]);
            Assert.Contains(accept.StartsWith("en", StringComparison.Ordinal) ? ",Charge,SD,9301," : ",应收,SD,9301,",
                localizedRows[2]);
            Assert.StartsWith(closing, localizedRows[3]);
            // Same saved set: values after the row type are identical in every language.
            Assert.Equal(rows[1..].Select(r => r[r.IndexOf(',', StringComparison.Ordinal)..]).Where((_, i) => i != 1),
                localizedRows[1..].Select(r => r[r.IndexOf(',', StringComparison.Ordinal)..]).Where((_, i) => i != 1));
            Assert.Equal("1", Assert.Single(localized.Headers.GetValues("X-Export-Row-Count")));
        }
        await using var verify = new MyErpDbContext(
            new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(database.ConnectionString).Options,
            [new FiStatementManifestDbModel()], new FixedCompany(company));
        Assert.Equal(1, await verify.Set<FiStatementManifestRecord>().CountAsync(x => x.CompanyId == company, Ct));
    }

    [Fact]
    public async Task BI_STMT_HTTP_002_SupplierStatementPassesFiPostedPayableAndSwaggerListsAllRoutes()
    {
        using var http = factory.CreateClient();
        using var openApi = await http.GetAsync("/openapi/v1.json", Ct);
        var routes = (await openApi.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("paths");
        foreach (var route in new[] { "client-statement", "client-statement/export", "supplier-statement",
                     "supplier-statement/export" })
        {
            var responses = routes.GetProperty("/api/v1/bi/reports/" + route).GetProperty("get")
                .GetProperty("responses");
            foreach (var status in new[] { "200", "400", "401", "403", "404", "409", "422", "500" })
                Assert.True(responses.TryGetProperty(status, out _), $"Missing {status} on {route}");
        }

        var company = await NewCompanyAsync();
        var (viewerId, token) = await CreateUserAsync(http);
        await GrantAsync(viewerId, company, "BI.SUPPLIER_STATEMENT.VIEW", "BI.SUPPLIER_STATEMENT.EXPORT",
            "AP.STATEMENT.VIEW");
        var (arId, arToken) = await CreateUserAsync(http);
        await GrantAsync(arId, company, "BI.SUPPLIER_STATEMENT.VIEW", "AR.STATEMENT.VIEW");
        long supplierId;
        await using (var db = new MyErpDbContext(
            new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(database.ConnectionString).Options,
            [new SupplierDbModel()], new FixedCompany(company)))
        {
            var supplier = new Supplier { CompanyId = company,
                Code = "S" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(),
                Name = "BI statement supplier", ReviewStatus = PartnerReviewStatus.Approved };
            db.Add(supplier);
            await db.SaveChangesAsync(Ct);
            supplierId = supplier.Id;
        }
        await using (var evidence = new MyErpDbContext(
            new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(database.ConnectionString).Options,
            [new PurchaseSourceDbModel(), new GlPeriodDbModel(), new GlJournalDbModel()], new FixedCompany(company)))
        {
            var day = new DateOnly(2026, 12, 1);
            var now = day.ToDateTime(new TimeOnly(12, 0));
            var period = new GlPeriod { CompanyId = company, StartDate = day, EndDate = day,
                CreatedAt = now, CreatedBy = viewerId, Version = 1 };
            evidence.Add(period);
            var key = new GlSourceKey { CompanyId = company, SourceModule = "PUR", SourceType = "PurchaseInvoice",
                SourceId = 9401, SourceVersion = 1, Fingerprint = "bi-ap-statement-9401",
                CreatedAt = now, CreatedBy = viewerId, Version = 1 };
            evidence.Add(key);
            await evidence.SaveChangesAsync(Ct);
            var journal = new GlJournal { CompanyId = company, PeriodId = period.Id, SourceKeyId = key.Id,
                BusinessDate = day, BaseCurrency = "TWD", TotalDebit = 100m, TotalCredit = 100m,
                CreatedAt = now, CreatedBy = viewerId, Version = 1 };
            evidence.Add(journal);
            await evidence.SaveChangesAsync(Ct);
            var source = new PurchaseSource { CompanyId = company, SupplierId = supplierId,
                SourceType = PurchaseSourceType.PurchaseInvoice, SourceId = 9401, SourceVersion = 1,
                Fingerprint = key.Fingerprint, GlJournalId = journal.Id, BusinessDate = day,
                Currency = "TWD", BaseCurrency = "TWD", ExchangeRate = 1m, NetAmount = 100m,
                GrossAmount = 100m, BaseNetAmount = 100m, BaseGrossAmount = 100m,
                CreatedAt = now, CreatedBy = viewerId, Version = 1 };
            evidence.Add(source);
            await evidence.SaveChangesAsync(Ct);
            evidence.Add(new PostedPayable { CompanyId = company, SupplierId = supplierId,
                PurchaseSourceId = source.Id, PostingDate = day, Currency = "TWD", BaseCurrency = "TWD",
                OriginalAmount = 100m, OpenAmount = 100m, OriginalBaseAmount = 100m, OpenBaseAmount = 100m,
                CreatedAt = now, CreatedBy = viewerId, Version = 1 });
            await evidence.SaveChangesAsync(Ct);
        }
        var path = $"/api/v1/bi/reports/supplier-statement?supplierId={supplierId}&from=2026-12-01&through=2026-12-31";
        await AssertProblemAsync(await SendAsync(http, path, arToken, company), HttpStatusCode.Forbidden);
        var missing = await AssertProblemAsync(await SendAsync(http,
            path.Replace($"supplierId={supplierId}", $"supplierId={supplierId + 100000}"), token, company),
            HttpStatusCode.NotFound);
        Assert.Equal("FI.STATEMENT.SUPPLIER_NOT_FOUND", missing.GetProperty("errorCode").GetString());

        var page = await ReadAsync(http, path, token, company);
        var id = page.GetProperty("manifestId").GetInt64();
        Assert.Equal(100m, page.GetProperty("charges").GetDecimal());
        Assert.Equal(100m, page.GetProperty("closing").GetDecimal());
        Assert.Equal("Charge", Assert.Single(page.GetProperty("lines").EnumerateArray())
            .GetProperty("movementKind").GetString());
        using var file = await SendAsync(http,
            path.Replace("supplier-statement?", "supplier-statement/export?") + $"&manifestId={id}", token, company,
            "en");
        Assert.Equal(HttpStatusCode.OK, file.StatusCode);
        Assert.Equal("en", Assert.Single(file.Content.Headers.ContentLanguage));
        var rows = (await file.Content.ReadAsStringAsync(Ct)).TrimStart('﻿')
            .Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(4, rows.Length);
        Assert.Contains("Movement,2026-12-01,", rows[2]);
        Assert.Contains(",Payable,PUR,9401,", rows[2]);
        Assert.StartsWith("Closing balance,2026-12-31,", rows[3]);
        using var hans = await SendAsync(http,
            path.Replace("supplier-statement?", "supplier-statement/export?") + $"&manifestId={id}", token, company,
            "zh-Hans");
        var hansRows = (await hans.Content.ReadAsStringAsync(Ct)).TrimStart('﻿')
            .Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.StartsWith("行类型,", hansRows[0]);
        Assert.Contains(",应付,PUR,9401,", hansRows[2]);
        Assert.StartsWith("期末余额,2026-12-31,", hansRows[3]);
        Assert.Equal(100m, decimal.Parse(rows[3].Split(',')[9], CultureInfo.InvariantCulture));
    }

    private async Task<long> NewCompanyAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var id = (await scope.ServiceProvider.GetRequiredService<OrganizationService>()
            .CreateCompanyAsync("B" + Guid.NewGuid().ToString("N")[..12], "BI finance", Ct)).Id;
        await using var db = new MyErpDbContext(
            new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(database.ConnectionString).Options,
            [new CurrencyDbModel()], new FixedCompany(id));
        db.Add(new Currency { CompanyId = id, Code = "TWD", Name = "Taiwan dollar", DecimalPlaces = 0, IsBase = true });
        await db.SaveChangesAsync(Ct);
        return id;
    }

    private async Task<(long Id, string Token)> CreateUserAsync(HttpClient client)
    {
        const string password = "Strong pass 2026!";
        var username = "bfi" + Guid.NewGuid().ToString("N")[..20];
        await using var scope = factory.Services.CreateAsyncScope();
        var user = await scope.ServiceProvider.GetRequiredService<SystemUserService>().CreateAsync(username, password, Ct);
        var challenge = await scope.ServiceProvider.GetRequiredService<CaptchaService>().CreateAsync(Ct);
        var login = await client.PostAsJsonAsync("/api/v1/sys/auth/login",
            new { username, password, captchaId = challenge.Id, captchaCode = challenge.Code }, Ct);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        return (user.Id, (await login.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("accessToken").GetString()!);
    }

    private async Task GrantAsync(long userId, long company, params string[] permissions)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleService>();
        var role = (await roles.CreateAsync(new RoleInput("R" + Guid.NewGuid().ToString("N")[..12],
            "BI finance", null, DataScope.Company, false, permissions), Ct)).Id;
        await roles.AssignAsync(userId, company, new UserCompanyAssignment(null, null, false, true, [role]), Ct);
    }

    private MyErpDbContext Context(long companyId) => new(
        new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(database.ConnectionString).Options,
        [new FiRevenueManifestDbModel(), new FiOpenArManifestDbModel()], new FixedCompany(companyId));

    private MyErpDbContext EvidenceContext(long companyId) => new(
        new DbContextOptionsBuilder<MyErpDbContext>().UseMyErpSqlServer(database.ConnectionString).Options,
        [new FiRevenueManifestDbModel(), new FiOpenArManifestDbModel(), new CustomerCreditDbModel(),
            new SalesSourceDbModel(), new CollectionDbModel(), new GlPeriodDbModel(), new GlJournalDbModel(),
            new AuditLogDbModel()],
        new FixedCompany(companyId));

    private static async Task<JsonElement> ReadAsync(HttpClient http, string path, string token, long company)
    {
        var response = await SendAsync(http, path, token, company);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }

    private static async Task<JsonElement> AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.False(string.IsNullOrWhiteSpace(problem.GetProperty("traceId").GetString()));
        return problem;
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, string path, string token, long companyId,
        string? acceptLanguage = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Add("X-Company-Id", companyId.ToString(CultureInfo.InvariantCulture));
        if (acceptLanguage is not null) request.Headers.Add("Accept-Language", acceptLanguage);
        return client.SendAsync(request, Ct);
    }

    private sealed class ApiFactory(TestDatabase database) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            database.UseTestDatabase(builder);
            builder.UseSetting("App:Logging:FileEnabled", "false");
        }
    }
}
