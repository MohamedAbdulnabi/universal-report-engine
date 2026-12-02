using System.Net;
using System.Text;

namespace UniversalReports.Core;

public interface IReportExporter
{
    /// <summary>Short format name used in URLs, for example <c>csv</c>.</summary>
    string Format { get; }

    string ContentType { get; }

    string FileExtension { get; }

    byte[] Export(ReportTable table, bool rightToLeft = false);
}

/// <summary>CSV with a UTF-8 BOM so Excel reads Arabic and other non-Latin text correctly.</summary>
public sealed class CsvExporter : IReportExporter
{
    public string Format => "csv";

    public string ContentType => "text/csv; charset=utf-8";

    public string FileExtension => ".csv";

    public byte[] Export(ReportTable table, bool rightToLeft = false)
    {
        var builder = new StringBuilder();
        builder.AppendJoin(',', table.Columns.Select(c => Escape(c.Title, protect: false))).Append("\r\n");

        foreach (var row in table.Rows)
        {
            for (var i = 0; i < row.Count; i++)
            {
                if (i > 0)
                {
                    builder.Append(',');
                }

                builder.Append(Escape(row[i], protect: table.Columns[i].Kind == ColumnKind.Text));
            }

            builder.Append("\r\n");
        }

        return new UTF8Encoding(encoderShouldEmitUTF8Identifier: true).GetPreamble()
            .Concat(Encoding.UTF8.GetBytes(builder.ToString()))
            .ToArray();
    }

    private static string Escape(string value, bool protect)
    {
        // Text cells that start with a formula character would run as formulas in Excel.
        if (protect && value.Length > 0 && value[0] is '=' or '+' or '-' or '@')
        {
            value = "'" + value;
        }

        return value.IndexOfAny([',', '"', '\r', '\n']) >= 0
            ? "\"" + value.Replace("\"", "\"\"") + "\""
            : value;
    }
}

/// <summary>A self-contained HTML table, printable to PDF from any browser.</summary>
public sealed class HtmlExporter : IReportExporter
{
    public string Format => "html";

    public string ContentType => "text/html; charset=utf-8";

    public string FileExtension => ".html";

    public byte[] Export(ReportTable table, bool rightToLeft = false)
    {
        static string encode(string text) => WebUtility.HtmlEncode(text);
        var builder = new StringBuilder();

        builder.Append("<!doctype html><html dir=\"").Append(rightToLeft ? "rtl" : "ltr").Append("\"><head><meta charset=\"utf-8\">");
        builder.Append("<title>").Append(encode(table.Title)).Append("</title>");
        builder.Append("<style>body{font-family:Segoe UI,Arial,sans-serif;margin:24px}table{border-collapse:collapse;width:100%}");
        builder.Append("th,td{border:1px solid #c9d1de;padding:6px 10px;text-align:start}th{background:#eef2f8}p.note{color:#8a5a00}</style></head><body>");
        builder.Append("<h1>").Append(encode(table.Title)).Append("</h1>");

        if (table.Truncated)
        {
            builder.Append("<p class=\"note\">Showing ").Append(table.Rows.Count).Append(" of ").Append(table.TotalRows).Append(" rows.</p>");
        }

        builder.Append("<table><thead><tr>");
        foreach (var column in table.Columns)
        {
            builder.Append("<th>").Append(encode(column.Title)).Append("</th>");
        }

        builder.Append("</tr></thead><tbody>");
        foreach (var row in table.Rows)
        {
            builder.Append("<tr>");
            foreach (var cell in row)
            {
                builder.Append("<td>").Append(encode(cell)).Append("</td>");
            }

            builder.Append("</tr>");
        }

        builder.Append("</tbody></table></body></html>");
        return Encoding.UTF8.GetBytes(builder.ToString());
    }
}
