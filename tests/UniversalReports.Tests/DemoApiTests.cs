using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace UniversalReports.Tests;

public class DemoApiTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client = factory.CreateClient();

    private async Task<JsonElement> GetJson(string url, string? role = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (role is not null)
        {
            request.Headers.Add("X-Role", role);
        }

        using var response = await _client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    [Fact]
    public async Task Lists_the_registered_reports()
    {
        var reports = await GetJson("/api/reports");

        Assert.Equal("trips", reports[0].GetProperty("key").GetString());
    }

    [Fact]
    public async Task Columns_hide_ignored_and_over_long_titles()
    {
        var columns = await GetJson("/api/reports/trips/columns");
        var keys = columns.EnumerateArray().Select(c => c.GetProperty("key").GetString()).ToList();

        Assert.Contains("ApprovedByManager", keys);
        Assert.DoesNotContain("AccessToken", keys);
        Assert.DoesNotContain("AuditNotes", keys);
    }

    [Fact]
    public async Task Filters_are_described_as_json_without_the_context_flag()
    {
        var filters = await GetJson("/api/reports/trips/filters");
        var byKey = filters.EnumerateArray().ToDictionary(f => f.GetProperty("key").GetString()!);

        Assert.DoesNotContain("IncludeCancelled", byKey.Keys);
        Assert.Equal("Choice", byKey["Status"].GetProperty("kind").GetString());
        Assert.Equal("Cancelled", byKey["Status"].GetProperty("options")[2].GetString());
        Assert.Equal("Date", byKey["From"].GetProperty("kind").GetString());
    }

    [Fact]
    public async Task Cancelled_trips_need_the_trusted_permission_not_a_query_flag()
    {
        var anonymous = await GetJson("/api/reports/trips/run?IncludeCancelled=true");
        var admin = await GetJson("/api/reports/trips/run", role: "admin");

        Assert.Equal(4, anonymous.GetProperty("totalRows").GetInt32());
        Assert.Equal(5, admin.GetProperty("totalRows").GetInt32());
    }

    [Fact]
    public async Task Csv_export_honours_filters_and_selected_columns()
    {
        var response = await _client.GetAsync("/api/reports/trips/run?format=csv&destination=aswan&columns=Title,ApprovedByManager");
        var text = await response.Content.ReadAsStringAsync();

        Assert.Equal("text/csv", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("Title", text);
        Assert.Contains("River cruise,Yes", text);
        Assert.DoesNotContain("Spring tour", text);
    }

    [Theory]
    [InlineData("/api/reports/nope/run", HttpStatusCode.NotFound)]
    [InlineData("/api/reports/trips/run?columns=Missing", HttpStatusCode.BadRequest)]
    [InlineData("/api/reports/trips/run?From=not-a-date", HttpStatusCode.BadRequest)]
    [InlineData("/api/reports/trips/run?format=pdf", HttpStatusCode.BadRequest)]
    public async Task Bad_requests_get_clear_status_codes(string url, HttpStatusCode expected)
    {
        var response = await _client.GetAsync(url);

        Assert.Equal(expected, response.StatusCode);
    }
}
