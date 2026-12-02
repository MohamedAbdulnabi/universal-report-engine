using UniversalReports.Core;
using UniversalReports.Demo;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));

builder.Services.AddScoped<ISearchService<TripSearch, TripRow>, TripSearchService>();
builder.Services.AddUniversalReports(reports => reports.Add<TripSearch, TripRow>("trips", "Trips overview"));

var app = builder.Build();

app.MapGet("/api/reports", (ReportRegistry registry) =>
    registry.All.Select(d => new { d.Key, d.Title }));

app.MapGet("/api/reports/{key}/columns", (string key, ReportEngine engine) =>
    engine.GetColumns(key));

app.MapGet("/api/reports/{key}/filters", (string key, ReportEngine engine) =>
    engine.GetFilters(key));

app.MapGet("/api/reports/{key}/run", async (
    string key,
    HttpContext http,
    ReportEngine engine,
    IEnumerable<IReportExporter> exporters,
    CancellationToken cancellationToken) =>
{
    var query = http.Request.Query;
    var format = query["format"].FirstOrDefault() ?? "json";

    var columns = query["columns"].FirstOrDefault()
        ?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    var filters = query
        .Where(p => p.Key is not ("format" or "columns"))
        .ToDictionary(p => p.Key, p => (string?)p.Value.ToString());

    // In a real host this comes from the authenticated user's permissions.
    var context = new Dictionary<string, object?>
    {
        ["HasException"] = http.Request.Headers["X-Role"] == "admin",
    };

    try
    {
        var table = await engine.RunAsync(new ReportRequest(key, filters, columns, context), cancellationToken);

        if (format.Equals("json", StringComparison.OrdinalIgnoreCase))
        {
            return Results.Json(table);
        }

        var exporter = exporters.FirstOrDefault(e => e.Format.Equals(format, StringComparison.OrdinalIgnoreCase));
        return exporter is null
            ? Results.Problem($"Unknown format '{format}'.", statusCode: StatusCodes.Status400BadRequest)
            : Results.File(exporter.Export(table), exporter.ContentType, $"{key}{exporter.FileExtension}");
    }
    catch (ReportNotFoundException ex)
    {
        return Results.Problem(ex.Message, statusCode: StatusCodes.Status404NotFound);
    }
    catch (ReportRequestException ex)
    {
        return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
    }
});

app.Run();

public partial class Program;
