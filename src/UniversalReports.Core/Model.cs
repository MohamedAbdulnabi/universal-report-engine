namespace UniversalReports.Core;

public enum ColumnKind
{
    Text,
    Number,
    Boolean,
    Date,
}

/// <summary>A column that can appear in a generated report.</summary>
public sealed record ReportColumn(string Key, string Title, ColumnKind Kind, int Order);

/// <summary>What the caller asks the engine to run.</summary>
/// <param name="Key">Registered report key.</param>
/// <param name="Filters">Raw user filters, matched to search-model properties by name (case-insensitive).</param>
/// <param name="Columns">Column keys to include, in order. Null or empty means all columns.</param>
/// <param name="Context">Trusted values supplied by the host (for example permissions), never by the end user.</param>
public sealed record ReportRequest(
    string Key,
    IReadOnlyDictionary<string, string?> Filters,
    IReadOnlyList<string>? Columns = null,
    IReadOnlyDictionary<string, object?>? Context = null);

/// <summary>A report ready to be exported. Every cell is already formatted as text.</summary>
public sealed record ReportTable(
    string Key,
    string Title,
    IReadOnlyList<ReportColumn> Columns,
    IReadOnlyList<IReadOnlyList<string>> Rows,
    bool Truncated,
    int TotalRows);

public sealed class ReportOptions
{
    /// <summary>Hard cap on exported rows. Rows beyond it are dropped and <see cref="ReportTable.Truncated"/> is set.</summary>
    public int MaxRows { get; set; } = 25_000;

    public string TrueLabel { get; set; } = "Yes";

    public string FalseLabel { get; set; } = "No";
}

public interface ISearchService<in TSearch, TRow>
{
    Task<IReadOnlyList<TRow>> SearchAsync(TSearch search, CancellationToken cancellationToken = default);
}

/// <summary>Marks a row property that must never appear as a report column.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class ReportIgnoreAttribute : Attribute;

/// <summary>
/// Marks a search-model property that is filled from the host's trusted context
/// (for example a permission flag) and can never be set from user filters.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class FromContextAttribute(string name) : Attribute
{
    public string Name { get; } = name;
}

public class ReportNotFoundException(string key) : Exception($"No report is registered with key '{key}'.");

public class ReportRequestException(string message) : ArgumentException(message);
