using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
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
        Assert.True((await ReadAsync(invalidId)).GetProperty("errors").TryGetProperty("id", out _));
        var missing = await SendAsync(client, HttpMethod.Get, Path + "/" + (id + 999999), viewer, company);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(FixedAssetDraftService.NotFoundCode, (await ReadAsync(missing)).GetProperty("errorCode").GetString());
        var duplicate = await SendAsync(client, HttpMethod.Post, Path, writer, company, draft);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(FixedAssetDraftService.DuplicateCode, (await ReadAsync(duplicate)).GetProperty("errorCode").GetString());
        var invalid = await SendAsync(client, HttpMethod.Post, Path, writer, company,
            draft with { cost = 0m, assetCode = code + "X" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.True((await ReadAsync(invalid)).GetProperty("errors").TryGetProperty("cost", out _));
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
        var immutable = await SendAsync(client, HttpMethod.Put, Path + "/" + id, writer, company,
            new { version = editedCard.GetProperty("version").GetInt32(), draft = draft with { assetCode = code + "X" } });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, immutable.StatusCode);
        Assert.Equal("FI.ASSET.CODE_IMMUTABLE", (await ReadAsync(immutable)).GetProperty("errorCode").GetString());
        Assert.Equal(afterEdit, await CountsAsync(company));

        await SetStatusAsync(id, "Pending");
        var pending = await SendAsync(client, HttpMethod.Put, Path + "/" + id, writer, company,
            new { version = editedCard.GetProperty("version").GetInt32(), draft });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, pending.StatusCode);
        Assert.Equal(FixedAssetDraftService.InvalidStatusCode, (await ReadAsync(pending)).GetProperty("errorCode").GetString());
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
        Assert.True((await ReadAsync(inactive)).GetProperty("errors").TryGetProperty("assetClassId", out _));
        Assert.Equal(initial, await CountsAsync(company));

        await SetClassStateAsync(assetClass, true, true);
        var deletedClass = await SendAsync(client, HttpMethod.Post, Path, token, company,
            draft with { assetCode = draft.assetCode + "D" });
        Assert.Equal(HttpStatusCode.BadRequest, deletedClass.StatusCode);
        Assert.True((await ReadAsync(deletedClass)).GetProperty("errors").TryGetProperty("assetClassId", out _));
        Assert.Equal(initial, await CountsAsync(company));

        await SetStatusAsync(id, "Posted");
        var posted = await SendAsync(client, HttpMethod.Put, Path + "/" + id, token, company,
            new { version, draft });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, posted.StatusCode);
        Assert.Equal(FixedAssetDraftService.InvalidStatusCode,
            (await ReadAsync(posted)).GetProperty("errorCode").GetString());
        Assert.Equal(initial, await CountsAsync(company));

        await SetStatusAsync(id, "Draft");
        await SoftDeleteAsync(id);
        var hidden = await SendAsync(client, HttpMethod.Get, Path + "/" + id, token, company);
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        var editDeleted = await SendAsync(client, HttpMethod.Put, Path + "/" + id, token, company,
            new { version, draft });
        Assert.Equal(HttpStatusCode.NotFound, editDeleted.StatusCode);
        Assert.Equal(initial, await CountsAsync(company));

        await SetClassStateAsync(assetClass, true, false);
        var reusedCode = await SendAsync(client, HttpMethod.Post, Path, token, company, draft);
        Assert.Equal(HttpStatusCode.Conflict, reusedCode.StatusCode);
        var conflict = await ReadAsync(reusedCode);
        Assert.Equal(FixedAssetDraftService.DuplicateCode, conflict.GetProperty("errorCode").GetString());
        Assert.False(string.IsNullOrWhiteSpace(conflict.GetProperty("traceId").GetString()));
        Assert.Equal(initial, await CountsAsync(company));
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
