using System.Globalization;
using System.Reflection;

namespace UniversalReports.Core;

/// <summary>
/// Builds a search model from raw string filters plus trusted host context.
/// Properties marked <see cref="FromContextAttribute"/> are only ever filled from the context.
/// </summary>
public static class SearchBinder
{
    public static object Bind(
        Type searchType,
        IReadOnlyDictionary<string, string?> filters,
        IReadOnlyDictionary<string, object?>? context = null)
    {
        var search = Activator.CreateInstance(searchType)
            ?? throw new InvalidOperationException($"Cannot create '{searchType.Name}'.");

        var lookup = new Dictionary<string, string?>(filters, StringComparer.OrdinalIgnoreCase);

        foreach (var property in searchType.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!property.CanWrite)
            {
                continue;
            }

            var fromContext = property.GetCustomAttribute<FromContextAttribute>();
            if (fromContext is not null)
            {
                if (context is not null && context.TryGetValue(fromContext.Name, out var trusted) && trusted is not null)
                {
                    property.SetValue(search, Coerce(trusted, property.PropertyType, property.Name));
                }

                continue;
            }

            if (lookup.TryGetValue(property.Name, out var raw) && !string.IsNullOrWhiteSpace(raw))
            {
                property.SetValue(search, Parse(raw.Trim(), property.PropertyType, property.Name));
            }
        }

        return search;
    }

    private static object Parse(string raw, Type target, string propertyName)
    {
        var type = Nullable.GetUnderlyingType(target) ?? target;

        try
        {
            if (type == typeof(string)) return raw;
            if (type.IsEnum) return Enum.Parse(type, raw, ignoreCase: true);
            if (type == typeof(bool)) return ParseBool(raw);
            if (type == typeof(DateOnly)) return DateOnly.Parse(raw, CultureInfo.InvariantCulture);
            if (type == typeof(DateTime)) return DateTime.Parse(raw, CultureInfo.InvariantCulture);
            if (type == typeof(Guid)) return Guid.Parse(raw);

            return Convert.ChangeType(raw, type, CultureInfo.InvariantCulture);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or OverflowException or InvalidCastException)
        {
            throw new ReportRequestException($"Filter '{propertyName}' has an invalid value '{raw}'.");
        }
    }

    private static bool ParseBool(string raw) => raw.ToLowerInvariant() switch
    {
        "true" or "1" or "yes" or "y" => true,
        "false" or "0" or "no" or "n" => false,
        _ => throw new FormatException($"'{raw}' is not a boolean."),
    };

    private static object Coerce(object value, Type target, string propertyName)
    {
        var type = Nullable.GetUnderlyingType(target) ?? target;
        if (type.IsInstanceOfType(value))
        {
            return value;
        }

        try
        {
            return Convert.ChangeType(value, type, CultureInfo.InvariantCulture);
        }
        catch (Exception ex) when (ex is FormatException or InvalidCastException or OverflowException)
        {
            throw new InvalidOperationException($"Context value for '{propertyName}' cannot be converted to {type.Name}.", ex);
        }
    }
}
