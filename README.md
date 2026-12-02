# Universal Report Engine

A small .NET library that turns **any existing search service into a report** (CSV or HTML/PDF-ready) without writing a report class per screen.

Most business apps already have a search screen: a filter model, a service that runs the query, and a row type. This library reuses exactly that. You register the pair once, and the engine discovers the columns, binds the user's filters, runs the search, formats the rows and exports them.

## Why

Writing one report per screen means the same four things get rewritten again and again: the column list, the filter parsing, the formatting, and the export. They drift apart, and every new screen costs a new report. Here those four are generic, and the only per-report code is one line of registration.

## How it works

```text
ReportRequest ──► SearchBinder ──► ISearchService<TSearch, TRow> ──► ReportEngine ──► ReportTable ──► Csv / Html exporter
 key, filters,     filters → typed     your existing search          discovers columns,   formatted       UTF-8 BOM CSV,
 columns, context  search model        (resolved from DI)            formats every cell   text cells      encoded HTML
```

| Piece | Responsibility |
|---|---|
| `ColumnDiscovery` | Reads the row type by reflection. Keeps simple properties (text, numbers, booleans, dates, enums), skips complex ones, `[ReportIgnore]` properties, and any column whose title is longer than 40 characters. Titles come from `[Display(Name=...)]` or the humanized property name. |
| `FilterDiscovery` | Describes the search model's filters (text, number, boolean, date, choice with its options) so a UI can build its form with no per-report code. Context-bound properties are never listed. |
| `SearchBinder` | Converts raw string filters (case-insensitive names) into the typed search model: nullable numbers, dates, enums, booleans. Bad values raise a `ReportRequestException` that names the filter. |
| `[FromContext("Name")]` | Marks a search property that is filled **only** from trusted host context (for example a permission flag), never from user filters. |
| `ReportEngine` | Runs the report, keeps the requested column order, formats cells (`true` becomes `Yes`, `null` becomes empty) and applies a row cap. |
| Exporters | `CsvExporter` (UTF-8 with BOM so Excel reads Arabic correctly, and formula-injection protection for text cells) and `HtmlExporter` (HTML-encoded, optional RTL, printable to PDF). |

### A design detail worth calling out: trusted context

A search model often has a property such as `IncludeCancelled` that depends on the caller's permissions. If a generic report runner forgets to fill it, the default `false` silently hides rows and the report comes back empty. Here such a property is declared with `[FromContext("HasException")]`: the host supplies it from the authenticated user, and a query-string flag cannot override it.

```csharp
public sealed class TripSearch
{
    public string? Destination { get; set; }
    public TripStatus? Status { get; set; }

    [FromContext("HasException")]
    public bool IncludeCancelled { get; set; }
}
```

## Quick start

Register the search service you already have, then register the report:

```csharp
builder.Services.AddScoped<ISearchService<TripSearch, TripRow>, TripSearchService>();
builder.Services.AddUniversalReports(reports =>
    reports.Add<TripSearch, TripRow>("trips", "Trips overview"));
```

Run it:

```csharp
var table = await engine.RunAsync(new ReportRequest(
    Key: "trips",
    Filters: new Dictionary<string, string?> { ["destination"] = "aswan" },
    Columns: ["Title", "ApprovedByManager"],
    Context: new Dictionary<string, object?> { ["HasException"] = user.IsAdmin }));

byte[] csv = new CsvExporter().Export(table);
```

## Try the sample API

```powershell
dotnet run --project samples/UniversalReports.Demo
```

| Request | Result |
|---|---|
| `GET /api/reports` | Registered reports |
| `GET /api/reports/trips/columns` | Discovered columns (ignored and over-long ones are absent) |
| `GET /api/reports/trips/filters` | Discovered filters (the context-bound flag is absent) |
| `GET /api/reports/trips/run?destination=aswan` | JSON table |
| `GET /api/reports/trips/run?format=csv&columns=Title,Status` | CSV download with chosen columns |
| `GET /api/reports/trips/run?format=html` | HTML page, printable to PDF |
| add header `X-Role: admin` | Includes cancelled trips (trusted context) |

Unknown report: `404`. Unknown column, bad filter value or unknown format: `400`.

## Tests

```powershell
dotnet test
```

33 tests cover column and filter discovery, filter binding, the trusted-context rule, formatting, the row cap, CSV and HTML export (escaping, BOM, formula neutralization), and the sample API end to end.

## Project layout

```text
src/UniversalReports.Core        the library (net10.0, one small dependency)
samples/UniversalReports.Demo    minimal API that registers one report
tests/UniversalReports.Tests     xUnit unit and integration tests
```

## License

MIT
