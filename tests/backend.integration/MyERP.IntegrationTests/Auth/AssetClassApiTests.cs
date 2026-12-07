using System.Globalization;
using System.Data.Common;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.AspNetCore.TestHost;
using MyERP.IntegrationTests.Database;
using MyERP.Modules.MasterData;
using MyERP.Modules.System.Application;
using MyERP.Modules.System.Application.Auth;
using MyERP.Modules.System.Application.Authorization;
using MyERP.Shared.Security;

namespace MyERP.IntegrationTests.Auth;

/// <summary>FI-FA-CLASS-006～009: authorised MD class maintenance over real HTTP and SQL.</summary>
public sealed class AssetClassApiTests(TestDatabase database) : IAsyncLifetime
{
    private const string Path = "/api/v1/md/asset-classes";
    private const string Password = "Strong pass 2026!";
    private ApiFactory factory = null!;
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() { factory = new ApiFactory(database); return ValueTask.CompletedTask; }
    public async ValueTask DisposeAsync() => await factory.DisposeAsync();

    [Fact]
    public async Task MaintenanceEnforcesSeparateGrantsCompanyBoundaryAndVersion()
    {
        var companyA = await CreateCompanyAsync();
        var companyB = await CreateCompanyAsync();
        var viewRole = await CreateRoleAsync(MasterDataPermissions.AssetClassView);
        var createRole = await CreateRoleAsync(MasterDataPermissions.AssetClassCreate);
        var editRole = await CreateRoleAsync(MasterDataPermissions.AssetClassEdit);
        var (viewerId, viewer) = await CreateUserAsync();
        var (creatorId, creator) = await CreateUserAsync();
        var (editorId, editor) = await CreateUserAsync();
        await AssignAsync(viewerId, companyA, viewRole);
        await AssignAsync(creatorId, companyA, createRole);
        await AssignAsync(editorId, companyA, editRole);
        using var client = factory.CreateClient();
        var code = "FA" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();

        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(client, HttpMethod.Get, Path, null, companyA)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(client, HttpMethod.Post, Path, viewer, companyA,
            new { code, name = "Plant" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(client, HttpMethod.Get, Path, creator, companyA)).StatusCode);
        var created = await SendAsync(client, HttpMethod.Post, Path, creator, companyA, new { code = code.ToLowerInvariant(), name = "Plant" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var saved = await ReadAsync(created);
        var id = saved.GetProperty("id").GetInt64();
        var version = saved.GetProperty("version").GetInt32();
        Assert.Equal(code, saved.GetProperty("code").GetString());

        var duplicate = await SendAsync(client, HttpMethod.Post, Path, creator, companyA, new { code, name = "Again" });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("MD.ASSET_CLASS.DUPLICATE_CODE", (await ReadAsync(duplicate)).GetProperty("errorCode").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(client, HttpMethod.Put, Path + "/" + id, viewer, companyA,
            new { name = "Edited", isActive = false, version })).StatusCode);
        var updated = await SendAsync(client, HttpMethod.Put, Path + "/" + id, editor, companyA,
            new { name = "Edited", isActive = false, version });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.False((await ReadAsync(updated)).GetProperty("isActive").GetBoolean());
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(client, HttpMethod.Put, Path + "/" + id, editor, companyA,
            new { name = "Stale", isActive = true, version })).StatusCode);

        var list = await SendAsync(client, HttpMethod.Get, Path + "?keyword=" + code, viewer, companyA);
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        var item = Assert.Single((await ReadAsync(list)).GetProperty("items").EnumerateArray());
        Assert.Equal(id, item.GetProperty("id").GetInt64());
        Assert.False(item.GetProperty("isActive").GetBoolean());
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(client, HttpMethod.Get, Path, viewer, companyB)).StatusCode);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await SendAsync(client, HttpMethod.Delete, Path + "/" + id, editor, companyA)).StatusCode);
    }

    [Fact]
    public async Task InvalidFieldsReturnNamedErrorsWithoutCreatingOrChangingAClass()
    {
        var company = await CreateCompanyAsync();
        var role = await CreateRoleAsync(MasterDataPermissions.AssetClassView,
            MasterDataPermissions.AssetClassCreate, MasterDataPermissions.AssetClassEdit);
        var (userId, token) = await CreateUserAsync();
        await AssignAsync(userId, company, role);
        using var client = factory.CreateClient();
        var code = "FA" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();

        foreach (var (body, field) in new (object Body, string Field)[]
        {
            (new { code = " ", name = "Plant" }, "code"),
            (new { code = "bad!", name = "Plant" }, "code"),
            (new { code = new string('A', 31), name = "Plant" }, "code"),
            (new { code, name = " " }, "name"),
            (new { code, name = new string('N', 201) }, "name")
        })
        {
            var response = await SendAsync(client, HttpMethod.Post, Path, token, company, body);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.True((await ReadAsync(response)).GetProperty("errors").TryGetProperty(field, out _));
        }

        foreach (var (query, field) in new[]
        {
            ("?page=0", "page"), ("?pageSize=201", "pageSize"), ("?sort=unknown", "sort")
        })
        {
            var response = await SendAsync(client, HttpMethod.Get, Path + query, token, company);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.True((await ReadAsync(response)).GetProperty("errors").TryGetProperty(field, out _));
        }

        var created = await SendAsync(client, HttpMethod.Post, Path, token, company, new { code, name = "Plant" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var saved = await ReadAsync(created);
        var id = saved.GetProperty("id").GetInt64();
        var version = saved.GetProperty("version").GetInt32();
        var invalidUpdate = await SendAsync(client, HttpMethod.Put, Path + "/" + id, token, company,
            new { name = " ", isActive = false, version });
        Assert.Equal(HttpStatusCode.BadRequest, invalidUpdate.StatusCode);
        Assert.True((await ReadAsync(invalidUpdate)).GetProperty("errors").TryGetProperty("name", out _));
        var list = await SendAsync(client, HttpMethod.Get, Path + "?keyword=" + code, token, company);
        var item = Assert.Single((await ReadAsync(list)).GetProperty("items").EnumerateArray());
        Assert.Equal("Plant", item.GetProperty("name").GetString());
        Assert.True(item.GetProperty("isActive").GetBoolean());
        Assert.Equal(version, item.GetProperty("version").GetInt32());
    }

    [Fact]
    public async Task ConcurrentCreationOfSameCompanyCodeLeavesOneClass()
    {
        var company = await CreateCompanyAsync();
        var role = await CreateRoleAsync(MasterDataPermissions.AssetClassView, MasterDataPermissions.AssetClassCreate);
        var (userId, token) = await CreateUserAsync();
        await AssignAsync(userId, company, role);
        using var firstClient = factory.CreateClient();
        using var secondClient = factory.CreateClient();
        var code = "FA" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();

        var responses = await Task.WhenAll(
            SendAsync(firstClient, HttpMethod.Post, Path, token, company, new { code, name = "First" }),
            SendAsync(secondClient, HttpMethod.Post, Path, token, company, new { code, name = "Second" }));
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
        var conflict = Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal("MD.ASSET_CLASS.DUPLICATE_CODE", (await ReadAsync(conflict)).GetProperty("errorCode").GetString());
        var list = await SendAsync(firstClient, HttpMethod.Get, Path + "?keyword=" + code, token, company);
        Assert.Single((await ReadAsync(list)).GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task UnexpectedClassReadFailureReturnsTraceIdWithoutChangingSavedClass()
    {
        var company = await CreateCompanyAsync();
        var role = await CreateRoleAsync(MasterDataPermissions.AssetClassView, MasterDataPermissions.AssetClassCreate);
        var (userId, token) = await CreateUserAsync();
        await AssignAsync(userId, company, role);
        using var client = factory.CreateClient();
        var code = "FA" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();
        var created = await SendAsync(client, HttpMethod.Post, Path, token, company, new { code, name = "Plant" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await ReadAsync(created)).GetProperty("id").GetInt64();

        var fault = new FailAssetClassRead();
        await using var brokenFactory = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddDbContext<MyERP.Shared.Infrastructure.Persistence.MyErpDbContext>((_, options) =>
                options.AddInterceptors(fault))));
        using var brokenClient = brokenFactory.CreateClient();
        await using var brokenScope = brokenFactory.Services.CreateAsyncScope();
        var db = brokenScope.ServiceProvider.GetRequiredService<MyERP.Shared.Infrastructure.Persistence.MyErpDbContext>();
        var username = await db.Set<MyERP.Modules.System.Domain.SystemUser>().Where(x => x.Id == userId)
            .Select(x => x.Username).SingleAsync(Ct);
        var challenge = await brokenScope.ServiceProvider.GetRequiredService<CaptchaService>().CreateAsync(Ct);
        var login = await brokenClient.PostAsJsonAsync("/api/v1/sys/auth/login",
            new { username, password = Password, captchaId = challenge.Id, captchaCode = challenge.Code }, Ct);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var brokenToken = (await ReadAsync(login)).GetProperty("accessToken").GetString();
        fault.Armed = true;
        var failed = await SendAsync(brokenClient, HttpMethod.Get, Path + "?keyword=" + code, brokenToken, company);
        Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
        var problem = await ReadAsync(failed);
        Assert.False(string.IsNullOrWhiteSpace(problem.GetProperty("traceId").GetString()));
        Assert.DoesNotContain("simulated class read fault", await failed.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        Assert.True(fault.Triggered);

        var after = await SendAsync(client, HttpMethod.Get, Path + "?keyword=" + code, token, company);
        Assert.Equal(HttpStatusCode.OK, after.StatusCode);
        var item = Assert.Single((await ReadAsync(after)).GetProperty("items").EnumerateArray());
        Assert.Equal(id, item.GetProperty("id").GetInt64());
        Assert.Equal("Plant", item.GetProperty("name").GetString());
    }

    private sealed class FailAssetClassRead : DbCommandInterceptor
    {
        public bool Armed { get; set; }
        public bool Triggered { get; private set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            if (Armed && command.CommandText.Contains("md_asset_class", StringComparison.OrdinalIgnoreCase))
            {
                Triggered = true;
                throw new InvalidOperationException("simulated class read fault");
            }
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    private async Task<long> CreateCompanyAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<OrganizationService>()
            .CreateCompanyAsync("FA" + Guid.NewGuid().ToString("N")[..12], "Company", Ct)).Id;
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
