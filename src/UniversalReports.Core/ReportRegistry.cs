namespace UniversalReports.Core;

public interface IReportDefinition
{
    string Key { get; }

    string Title { get; }

    Type SearchType { get; }

    Type RowType { get; }

    Task<IReadOnlyList<object?>> SearchAsync(IServiceProvider services, object search, CancellationToken cancellationToken);
}

/// <summary>Connects a report key to the <see cref="ISearchService{TSearch,TRow}"/> that already powers a screen.</summary>
public sealed class ReportDefinition<TSearch, TRow>(string key, string title) : IReportDefinition
    where TSearch : class, new()
{
    public string Key { get; } = key;

    public string Title { get; } = title;

    public Type SearchType => typeof(TSearch);

    public Type RowType => typeof(TRow);

    public async Task<IReadOnlyList<object?>> SearchAsync(
        IServiceProvider services,
        object search,
        CancellationToken cancellationToken)
    {
        var service = services.GetService(typeof(ISearchService<TSearch, TRow>)) as ISearchService<TSearch, TRow>
            ?? throw new InvalidOperationException(
                $"No ISearchService<{typeof(TSearch).Name}, {typeof(TRow).Name}> is registered.");

        var rows = await service.SearchAsync((TSearch)search, cancellationToken).ConfigureAwait(false);
        return rows.Cast<object?>().ToList();
    }
}

public sealed class ReportRegistry
{
    private readonly Dictionary<string, IReportDefinition> _definitions = new(StringComparer.OrdinalIgnoreCase);

    public IEnumerable<IReportDefinition> All => _definitions.Values;

    public ReportRegistry Add<TSearch, TRow>(string key, string title)
        where TSearch : class, new()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        if (!_definitions.TryAdd(key, new ReportDefinition<TSearch, TRow>(key, title)))
        {
            throw new InvalidOperationException($"A report with key '{key}' is already registered.");
        }

        return this;
    }

    public IReportDefinition Get(string key) =>
        _definitions.TryGetValue(key, out var definition) ? definition : throw new ReportNotFoundException(key);
}
