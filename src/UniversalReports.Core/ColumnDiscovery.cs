using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Text.RegularExpressions;

namespace UniversalReports.Core;

/// <summary>Finds the columns of a row type by reflection, so no per-report column list is needed.</summary>
public static partial class ColumnDiscovery
{
    /// <summary>Columns whose title is longer than this are skipped: they are almost always unreadable sentences, not labels.</summary>
    public const int MaxTitleLength = 40;

    public static IReadOnlyList<ReportColumn> Discover(Type rowType)
    {
        ArgumentNullException.ThrowIfNull(rowType);

        var columns = new List<ReportColumn>();
        var position = 0;

        foreach (var property in rowType.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            position++;

            if (!property.CanRead || property.GetIndexParameters().Length > 0)
            {
                continue;
            }

            if (property.IsDefined(typeof(ReportIgnoreAttribute)) || !TryGetKind(property.PropertyType, out var kind))
            {
                continue;
            }

            var display = property.GetCustomAttribute<DisplayAttribute>();
            var title = (display?.GetName() ?? Humanize(property.Name)).Trim();

            if (title.Length == 0 || title.Length > MaxTitleLength)
            {
                continue;
            }

            columns.Add(new ReportColumn(property.Name, title, kind, display?.GetOrder() ?? position));
        }

        return columns.OrderBy(c => c.Order).ToList();
    }

    internal static bool TryGetKind(Type type, out ColumnKind kind)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;

        if (type == typeof(bool))
        {
            kind = ColumnKind.Boolean;
        }
        else if (type == typeof(DateTime) || type == typeof(DateTimeOffset) || type == typeof(DateOnly))
        {
            kind = ColumnKind.Date;
        }
        else if (type == typeof(string) || type == typeof(char) || type.IsEnum || type == typeof(Guid))
        {
            kind = ColumnKind.Text;
        }
        else if (type.IsPrimitive || type == typeof(decimal))
        {
            kind = ColumnKind.Number;
        }
        else
        {
            kind = default;
            return false;
        }

        return true;
    }

    internal static string Humanize(string name) => WordBoundary().Replace(name, " ");

    [GeneratedRegex("(?<=[a-z0-9])(?=[A-Z])")]
    private static partial Regex WordBoundary();
}
