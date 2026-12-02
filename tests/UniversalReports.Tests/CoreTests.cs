using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.DependencyInjection;
using UniversalReports.Core;

namespace UniversalReports.Tests;

public sealed class PersonRow
{
    public int Id { get; set; }

    public string FirstName { get; set; } = string.Empty;

    [Display(Name = "Approved by manager", Order = 0)]
    public bool Approved { get; set; }

    public DateOnly Birthday { get; set; }

    public decimal? Salary { get; set; }

    [ReportIgnore]
    public string Secret { get; set; } = string.Empty;

    public List<string> Tags { get; set; } = [];

    [Display(Name = "A very long title that should never be shown as a column header")]
    public string LongTitle { get; set; } = string.Empty;
}

public sealed class PersonSearch
{
    public string? Name { get; set; }

    public int? MinId { get; set; }

    public DateOnly? Since { get; set; }

    public bool Active { get; set; }

    public PersonKind? Kind { get; set; }

    [FromContext("CanSeeAll")]
    public bool SeeAll { get; set; }
}

public enum PersonKind
{
    Staff,
    Guest,
}

public sealed class PersonService(List<PersonRow> rows) : ISearchService<PersonSearch, PersonRow>
{
    public PersonSearch? LastSearch { get; private set; }

    public Task<IReadOnlyList<PersonRow>> SearchAsync(PersonSearch search, CancellationToken cancellationToken = default)
    {
        LastSearch = search;
        return Task.FromResult<IReadOnlyList<PersonRow>>(rows);
    }
}

public class ColumnDiscoveryTests
{
    [Fact]
    public void Returns_only_simple_visible_columns()
    {
        var keys = ColumnDiscovery.Discover(typeof(PersonRow)).Select(c => c.Key);

        Assert.Equal(["Approved", "Id", "FirstName", "Birthday", "Salary"], keys);
    }

    [Fact]
    public void Skips_titles_longer_than_the_limit()
    {
        var titles = ColumnDiscovery.Discover(typeof(PersonRow)).Select(c => c.Title);

        Assert.DoesNotContain(titles, t => t.Length > ColumnDiscovery.MaxTitleLength);
    }

    [Fact]
    public void Humanizes_property_names_and_honours_display_names()
    {
        var titles = ColumnDiscovery.Discover(typeof(PersonRow)).ToDictionary(c => c.Key, c => c.Title);

        Assert.Equal("First Name", titles["FirstName"]);
        Assert.Equal("Approved by manager", titles["Approved"]);
    }

    [Fact]
    public void Maps_clr_types_to_column_kinds()
    {
        var kinds = ColumnDiscovery.Discover(typeof(PersonRow)).ToDictionary(c => c.Key, c => c.Kind);

        Assert.Equal(ColumnKind.Boolean, kinds["Approved"]);
        Assert.Equal(ColumnKind.Number, kinds["Id"]);
        Assert.Equal(ColumnKind.Number, kinds["Salary"]);
        Assert.Equal(ColumnKind.Date, kinds["Birthday"]);
        Assert.Equal(ColumnKind.Text, kinds["FirstName"]);
    }

    [Fact]
    public void Display_order_wins_over_declaration_order()
    {
        Assert.Equal("Approved", ColumnDiscovery.Discover(typeof(PersonRow))[0].Key);
    }
}

public class FilterDiscoveryTests
{
    [Fact]
    public void Describes_every_user_facing_filter_with_its_kind()
    {
        var kinds = FilterDiscovery.Discover(typeof(PersonSearch)).ToDictionary(f => f.Key, f => f.Kind);

        Assert.Equal(FilterKind.Text, kinds["Name"]);
        Assert.Equal(FilterKind.Number, kinds["MinId"]);
        Assert.Equal(FilterKind.Date, kinds["Since"]);
        Assert.Equal(FilterKind.Boolean, kinds["Active"]);
        Assert.Equal(FilterKind.Choice, kinds["Kind"]);
    }

    [Fact]
    public void Never_offers_context_bound_properties_to_the_user()
    {
        var keys = FilterDiscovery.Discover(typeof(PersonSearch)).Select(f => f.Key);

        Assert.DoesNotContain("SeeAll", keys);
    }

    [Fact]
    public void Choice_filters_list_the_enum_names()
    {
        var kind = FilterDiscovery.Discover(typeof(PersonSearch)).Single(f => f.Key == "Kind");

        Assert.Equal(["Staff", "Guest"], kind.Options);
    }

    [Fact]
    public void Titles_are_humanized()
    {
        var title = FilterDiscovery.Discover(typeof(PersonSearch)).Single(f => f.Key == "MinId").Title;

        Assert.Equal("Min Id", title);
    }
}

public class SearchBinderTests
{
    private static readonly IReadOnlyDictionary<string, object?> NoContext = new Dictionary<string, object?>();

    private static PersonSearch Bind(Dictionary<string, string?> filters, IReadOnlyDictionary<string, object?>? context = null) =>
        (PersonSearch)SearchBinder.Bind(typeof(PersonSearch), filters, context ?? NoContext);

    [Fact]
    public void Converts_strings_numbers_dates_bools_and_enums()
    {
        var search = Bind(new()
        {
            ["name"] = " Sara ",
            ["MINID"] = "7",
            ["Since"] = "2026-03-01",
            ["active"] = "yes",
            ["kind"] = "guest",
        });

        Assert.Equal("Sara", search.Name);
        Assert.Equal(7, search.MinId);
        Assert.Equal(new DateOnly(2026, 3, 1), search.Since);
        Assert.True(search.Active);
        Assert.Equal(PersonKind.Guest, search.Kind);
    }

    [Fact]
    public void Blank_filters_are_ignored()
    {
        var search = Bind(new() { ["Name"] = "  ", ["MinId"] = "" });

        Assert.Null(search.Name);
        Assert.Null(search.MinId);
    }

    [Fact]
    public void Invalid_values_raise_a_request_error_naming_the_filter()
    {
        var ex = Assert.Throws<ReportRequestException>(() => Bind(new() { ["MinId"] = "abc" }));

        Assert.Contains("MinId", ex.Message);
    }

    [Fact]
    public void Context_properties_come_only_from_the_trusted_context()
    {
        var fromUser = Bind(new() { ["SeeAll"] = "true" });
        var fromHost = Bind([], new Dictionary<string, object?> { ["CanSeeAll"] = true });

        Assert.False(fromUser.SeeAll);
        Assert.True(fromHost.SeeAll);
    }
}

public class ReportEngineTests
{
    private static (ReportEngine Engine, PersonService Service) Create(List<PersonRow> rows, Action<ReportOptions>? options = null)
    {
        var service = new PersonService(rows);
        var provider = new ServiceCollection()
            .AddSingleton<ISearchService<PersonSearch, PersonRow>>(service)
            .AddUniversalReports(r => r.Add<PersonSearch, PersonRow>("people", "People"), options)
            .BuildServiceProvider();

        return (provider.GetRequiredService<ReportEngine>(), service);
    }

    private static ReportRequest Request(IReadOnlyList<string>? columns = null, IReadOnlyDictionary<string, object?>? context = null) =>
        new("people", new Dictionary<string, string?>(), columns, context);

    [Fact]
    public async Task Formats_values_and_keeps_the_requested_column_order()
    {
        var (engine, _) = Create([new() { Id = 1, FirstName = "Sara", Approved = true, Birthday = new(2000, 1, 2), Salary = 1500.5m }]);

        var table = await engine.RunAsync(Request(["Salary", "Approved", "FirstName"]));

        Assert.Equal(["Salary", "Approved", "FirstName"], table.Columns.Select(c => c.Key));
        Assert.Equal(["1500.5", "Yes", "Sara"], table.Rows[0]);
    }

    [Fact]
    public async Task Nulls_become_empty_cells_and_false_becomes_no()
    {
        var (engine, _) = Create([new() { Id = 2, FirstName = "Omar", Approved = false }]);

        var table = await engine.RunAsync(Request(["Approved", "Salary"]));

        Assert.Equal(["No", ""], table.Rows[0]);
    }

    [Fact]
    public async Task Unknown_columns_are_rejected_instead_of_ignored()
    {
        var (engine, _) = Create([]);

        await Assert.ThrowsAsync<ReportRequestException>(() => engine.RunAsync(Request(["Nope"])));
    }

    [Fact]
    public async Task Unknown_reports_raise_not_found()
    {
        var (engine, _) = Create([]);

        await Assert.ThrowsAsync<ReportNotFoundException>(() =>
            engine.RunAsync(new ReportRequest("missing", new Dictionary<string, string?>())));
    }

    [Fact]
    public async Task Rows_beyond_the_cap_are_dropped_and_flagged()
    {
        var rows = Enumerable.Range(1, 5).Select(i => new PersonRow { Id = i }).ToList();
        var (engine, _) = Create(rows, o => o.MaxRows = 3);

        var table = await engine.RunAsync(Request(["Id"]));

        Assert.Equal(3, table.Rows.Count);
        Assert.Equal(5, table.TotalRows);
        Assert.True(table.Truncated);
    }

    [Fact]
    public async Task Host_context_reaches_the_search_model()
    {
        var (engine, service) = Create([]);

        await engine.RunAsync(Request(context: new Dictionary<string, object?> { ["CanSeeAll"] = true }));

        Assert.True(service.LastSearch!.SeeAll);
    }

    [Fact]
    public void Registering_the_same_key_twice_fails()
    {
        var registry = new ReportRegistry().Add<PersonSearch, PersonRow>("people", "People");

        Assert.Throws<InvalidOperationException>(() => registry.Add<PersonSearch, PersonRow>("PEOPLE", "Again"));
    }
}

public class ExporterTests
{
    private static ReportTable Table(params string[][] rows) => new(
        "k",
        "Title <b>",
        [new("Name", "Name", ColumnKind.Text, 1), new("Qty", "Qty", ColumnKind.Number, 2)],
        rows.Select(r => (IReadOnlyList<string>)r).ToList(),
        Truncated: false,
        TotalRows: rows.Length);

    [Fact]
    public void Csv_starts_with_a_bom_and_escapes_commas_quotes_and_newlines()
    {
        var bytes = new CsvExporter().Export(Table(["a,b", "1"], ["say \"hi\"", "2"], ["two\nlines", "3"]));
        var text = System.Text.Encoding.UTF8.GetString(bytes);

        Assert.Equal([0xEF, 0xBB, 0xBF], bytes.Take(3));
        Assert.Contains("\"a,b\",1", text);
        Assert.Contains("\"say \"\"hi\"\"\",2", text);
        Assert.Contains("\"two\nlines\",3", text);
    }

    [Fact]
    public void Csv_neutralizes_formula_cells_in_text_columns_only()
    {
        var text = System.Text.Encoding.UTF8.GetString(new CsvExporter().Export(Table(["=SUM(A1)", "-5"])));

        Assert.Contains("'=SUM(A1),-5", text);
    }

    [Fact]
    public void Html_encodes_content_and_sets_direction()
    {
        var html = System.Text.Encoding.UTF8.GetString(new HtmlExporter().Export(Table(["<script>x</script>", "1"]), rightToLeft: true));

        Assert.Contains("dir=\"rtl\"", html);
        Assert.Contains("&lt;script&gt;x&lt;/script&gt;", html);
        Assert.DoesNotContain("<script>", html);
        Assert.Contains("Title &lt;b&gt;", html);
    }

    [Fact]
    public void Html_mentions_truncation()
    {
        var table = Table(["a", "1"]) with { Truncated = true, TotalRows = 10 };

        var html = System.Text.Encoding.UTF8.GetString(new HtmlExporter().Export(table));

        Assert.Contains("Showing 1 of 10 rows", html);
    }
}
