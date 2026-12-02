using System.ComponentModel.DataAnnotations;
using UniversalReports.Core;

namespace UniversalReports.Demo;

public enum TripStatus
{
    Planned,
    Confirmed,
    Cancelled,
}

/// <summary>The row type of the sample report. Reflection turns its properties into report columns.</summary>
public sealed class TripRow
{
    public int Id { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Destination { get; set; } = string.Empty;

    public int Capacity { get; set; }

    public int Booked { get; set; }

    public DateOnly StartDate { get; set; }

    public TripStatus Status { get; set; }

    [Display(Name = "Approved by manager")]
    public bool ApprovedByManager { get; set; }

    // Skipped automatically: the title is longer than ColumnDiscovery.MaxTitleLength.
    [Display(Name = "Free-text notes written by the audit team during the yearly review")]
    public string? AuditNotes { get; set; }

    // Never shown in any report.
    [ReportIgnore]
    public string AccessToken { get; set; } = string.Empty;
}

public sealed class TripSearch
{
    public string? Destination { get; set; }

    public TripStatus? Status { get; set; }

    public DateOnly? From { get; set; }

    public DateOnly? To { get; set; }

    /// <summary>
    /// Filled from the host's trusted context, never from the query string.
    /// Without it, cancelled trips stay hidden, so a missing value must not silently empty the report.
    /// </summary>
    [FromContext("HasException")]
    public bool IncludeCancelled { get; set; }
}

public sealed class TripSearchService : ISearchService<TripSearch, TripRow>
{
    private static readonly TripRow[] Data =
    [
        new() { Id = 1, Title = "Spring tour", Destination = "Alexandria", Capacity = 40, Booked = 38, StartDate = new(2026, 3, 14), Status = TripStatus.Confirmed, ApprovedByManager = true, AccessToken = "x1" },
        new() { Id = 2, Title = "Desert camp", Destination = "Siwa", Capacity = 25, Booked = 12, StartDate = new(2026, 4, 2), Status = TripStatus.Planned, ApprovedByManager = false, AccessToken = "x2" },
        new() { Id = 3, Title = "River cruise", Destination = "Aswan", Capacity = 60, Booked = 60, StartDate = new(2026, 5, 9), Status = TripStatus.Confirmed, ApprovedByManager = true, AuditNotes = "Fully booked", AccessToken = "x3" },
        new() { Id = 4, Title = "Mountain trek", Destination = "Sinai", Capacity = 20, Booked = 3, StartDate = new(2026, 6, 21), Status = TripStatus.Cancelled, ApprovedByManager = true, AuditNotes = "Weather", AccessToken = "x4" },
        new() { Id = 5, Title = "City walk", Destination = "Cairo", Capacity = 30, Booked = 18, StartDate = new(2026, 7, 5), Status = TripStatus.Planned, ApprovedByManager = false, AccessToken = "x5" },
    ];

    public Task<IReadOnlyList<TripRow>> SearchAsync(TripSearch search, CancellationToken cancellationToken = default)
    {
        IEnumerable<TripRow> query = Data;

        if (!search.IncludeCancelled)
        {
            query = query.Where(t => t.Status != TripStatus.Cancelled);
        }

        if (!string.IsNullOrWhiteSpace(search.Destination))
        {
            query = query.Where(t => t.Destination.Contains(search.Destination, StringComparison.OrdinalIgnoreCase));
        }

        if (search.Status is { } status)
        {
            query = query.Where(t => t.Status == status);
        }

        if (search.From is { } from)
        {
            query = query.Where(t => t.StartDate >= from);
        }

        if (search.To is { } to)
        {
            query = query.Where(t => t.StartDate <= to);
        }

        return Task.FromResult<IReadOnlyList<TripRow>>(query.ToList());
    }
}
