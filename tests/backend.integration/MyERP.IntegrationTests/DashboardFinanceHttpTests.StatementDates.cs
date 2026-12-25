using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace MyERP.IntegrationTests;

/// <summary>FI-STMT-006: a missing or malformed statement date is a 400 that names the date and saves nothing.</summary>
public sealed partial class DashboardFinanceHttpTests
{
    [Theory]
    [InlineData("POST", "from", "missing")]
    [InlineData("POST", "from", "malformed")]
    [InlineData("POST", "through", "missing")]
    [InlineData("POST", "through", "malformed")]
    [InlineData("GET", "from", "missing")]
    [InlineData("GET", "from", "malformed")]
    [InlineData("GET", "through", "missing")]
    [InlineData("GET", "through", "malformed")]
    public async Task FI_STMT_006_HTTP_MissingAndMalformedDatesReturnFieldErrorsWithoutSavingManifest(
        string method, string field, string kind)
    {
        using var http = factory.CreateClient();
        var company = await NewCompanyAsync();
        var (viewerId, token) = await CreateUserAsync(http);
        await GrantAsync(viewerId, company, "AR.STATEMENT.VIEW");
        var customerId = await AddStatementCustomerAsync(company);
        const string path = "/api/v1/ar/customer-statement-sources";

        // Control: the same request with both dates valid succeeds, so only the date can cause the refusal.
        var captured = await SendDatesAsync(HttpMethod.Post, path, "\"2026-12-01\"", "\"2026-12-02\"");
        Assert.Equal(HttpStatusCode.OK, captured.StatusCode);
        var saved = await captured.Content.ReadFromJsonAsync<JsonElement>(Ct);
        var target = method == "POST" ? path : $"{path}/{saved.GetProperty("manifestId").GetInt64()}";
        if (method == "GET")
            Assert.Equal(HttpStatusCode.OK,
                (await SendDatesAsync(HttpMethod.Get, target, "2026-12-01", "2026-12-02")).StatusCode);
        var before = await StatementEvidenceAsync(company);
        Assert.Equal(1, before["ar_statement_manifest"].Rows);

        // Null means the field is left out of the request.
        string?[] values = (method, kind) switch
        {
            (_, "missing") => [null],
            ("POST", _) => ["\"not-a-date\"", "\"2026-02-30\"", "\"2026-13-01\"", "\"01/12/2026\"", "\"\"", "null", "20261201"],
            _ => ["not-a-date", "2026-02-30", "2026-13-01"],
        };
        // A JSON value that cannot be converted is reported by its JSON path; every other refusal by the field name.
        var key = method == "POST" && kind == "malformed" ? $"$.{field}" : field;
        var otherField = field == "from" ? "through" : "from";
        foreach (var value in values)
        {
            var valid = (string date) => method == "POST" ? $"\"{date}\"" : date;
            var response = await SendDatesAsync(new HttpMethod(method), target,
                field == "from" ? value : valid("2026-12-01"),
                field == "through" ? value : valid("2026-12-02"));
            var problem = await AssertProblemAsync(response, HttpStatusCode.BadRequest);
            Assert.Equal("https://myerp.local/errors/validation", problem.GetProperty("type").GetString());
            // Text that cannot be read as a date is refused by request binding, which sends no errorCode.
            if (kind == "missing")
                Assert.Equal("COMMON.REQUEST.VALIDATION_FAILED", problem.GetProperty("errorCode").GetString());
            var errors = problem.GetProperty("errors");
            Assert.True(errors.TryGetProperty(key, out var messages), $"{value ?? "(missing)"}: {errors.GetRawText()}");
            Assert.Contains(messages.EnumerateArray(), x => !string.IsNullOrWhiteSpace(x.GetString()));
            Assert.DoesNotContain(errors.EnumerateObject(), x => x.Name.EndsWith(otherField, StringComparison.OrdinalIgnoreCase));
            await AssertStatementEvidenceAsync(before, company, $"{method} {field} {value ?? "(missing)"}");
        }

        Task<HttpResponseMessage> SendDatesAsync(HttpMethod verb, string url, string? from, string? through)
        {
            var dates = new[] { ("from", from), ("through", through) }.Where(x => x.Item2 is not null).ToArray();
            var request = verb == HttpMethod.Post
                ? new HttpRequestMessage(verb, url)
                {
                    Content = new StringContent(
                        $"{{\"customerId\":{customerId}{string.Concat(dates.Select(x => $",\"{x.Item1}\":{x.Item2}"))}}}",
                        Encoding.UTF8, "application/json"),
                }
                : new HttpRequestMessage(verb,
                    $"{url}?customerId={customerId}{string.Concat(dates.Select(x => $"&{x.Item1}={Uri.EscapeDataString(x.Item2!)}"))}");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Headers.Add("X-Company-Id", company.ToString(CultureInfo.InvariantCulture));
            return http.SendAsync(request, Ct);
        }
    }
}
