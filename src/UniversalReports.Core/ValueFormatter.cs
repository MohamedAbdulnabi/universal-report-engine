using System.Globalization;

namespace UniversalReports.Core;

internal static class ValueFormatter
{
    public static string Format(object? value, ReportOptions options) => value switch
    {
        null => string.Empty,
        bool flag => flag ? options.TrueLabel : options.FalseLabel,
        DateOnly date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        DateTime stamp => FormatDateTime(stamp),
        DateTimeOffset stamp => FormatDateTime(stamp.DateTime),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty,
    };

    private static string FormatDateTime(DateTime stamp) =>
        stamp.TimeOfDay == TimeSpan.Zero
            ? stamp.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : stamp.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
}
