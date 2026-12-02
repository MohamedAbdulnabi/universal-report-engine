using System.ComponentModel.DataAnnotations;
using System.Reflection;

namespace UniversalReports.Core;

public enum FilterKind
{
    Text,
    Number,
    Boolean,
    Date,
    Choice,
}

/// <summary>One filter a UI can render for a report. <paramref name="Options"/> is filled for choice filters.</summary>
public sealed record FilterField(string Key, string Title, FilterKind Kind, IReadOnlyList<string> Options);

/// <summary>Describes a search model's filters by reflection, so a UI can build its form without per-report code.</summary>
public static class FilterDiscovery
{
    public static IReadOnlyList<FilterField> Discover(Type searchType)
    {
        ArgumentNullException.ThrowIfNull(searchType);

        var fields = new List<FilterField>();

        foreach (var property in searchType.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            // Context-bound properties are set by the host and must never be offered to the user.
            if (!property.CanWrite
                || property.IsDefined(typeof(FromContextAttribute))
                || property.IsDefined(typeof(ReportIgnoreAttribute)))
            {
                continue;
            }

            var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
            var options = Array.Empty<string>();
            FilterKind kind;

            if (type.IsEnum)
            {
                kind = FilterKind.Choice;
                options = Enum.GetNames(type);
            }
            else if (type == typeof(bool))
            {
                kind = FilterKind.Boolean;
            }
            else if (type == typeof(DateTime) || type == typeof(DateOnly) || type == typeof(DateTimeOffset))
            {
                kind = FilterKind.Date;
            }
            else if (type == typeof(string) || type == typeof(Guid) || type == typeof(char))
            {
                kind = FilterKind.Text;
            }
            else if (type.IsPrimitive || type == typeof(decimal))
            {
                kind = FilterKind.Number;
            }
            else
            {
                continue;
            }

            var title = property.GetCustomAttribute<DisplayAttribute>()?.GetName() ?? ColumnDiscovery.Humanize(property.Name);
            fields.Add(new FilterField(property.Name, title, kind, options));
        }

        return fields;
    }
}
