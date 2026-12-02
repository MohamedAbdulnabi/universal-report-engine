using System.Reflection;

namespace UniversalReports.Core;

/// <summary>Runs any registered report: binds filters, calls the search service, and formats the rows.</summary>
public sealed class ReportEngine(IServiceProvider services, ReportRegistry registry, ReportOptions options)
{
    public IReadOnlyList<ReportColumn> GetColumns(string key) =>
        ColumnDiscovery.Discover(registry.Get(key).RowType);

    public IReadOnlyList<FilterField> GetFilters(string key) =>
        FilterDiscovery.Discover(registry.Get(key).SearchType);

    public async Task<ReportTable> RunAsync(ReportRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var definition = registry.Get(request.Key);
        var columns = SelectColumns(ColumnDiscovery.Discover(definition.RowType), request.Columns);
        var search = SearchBinder.Bind(definition.SearchType, request.Filters, request.Context);

        var rows = await definition.SearchAsync(services, search, cancellationToken).ConfigureAwait(false);

        var properties = columns
            .Select(c => definition.RowType.GetProperty(c.Key, BindingFlags.Public | BindingFlags.Instance)!)
            .ToArray();

        var formatted = rows
            .Take(options.MaxRows)
            .Select(row => (IReadOnlyList<string>)properties
                .Select(p => ValueFormatter.Format(p.GetValue(row), options))
                .ToList())
            .ToList();

        return new ReportTable(definition.Key, definition.Title, columns, formatted, rows.Count > options.MaxRows, rows.Count);
    }

    private static IReadOnlyList<ReportColumn> SelectColumns(IReadOnlyList<ReportColumn> available, IReadOnlyList<string>? requested)
    {
        if (requested is null || requested.Count == 0)
        {
            return available;
        }

        var byKey = available.ToDictionary(c => c.Key, StringComparer.OrdinalIgnoreCase);
        var selected = new List<ReportColumn>(requested.Count);

        foreach (var key in requested.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!byKey.TryGetValue(key, out var column))
            {
                throw new ReportRequestException($"Unknown column '{key}'.");
            }

            selected.Add(column);
        }

        return selected;
    }
}
