using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;

namespace Registry.Reporting;

public class ReportGenerator
{
    public static string ExportToCsv(IEnumerable<IDictionary<string, object>> rows)
    {
        if (rows == null || !rows.Any())
            return string.Empty;

        var sb = new StringBuilder();
        var headers = rows.First().Keys.ToList();
        sb.AppendLine(string.Join(",", headers.Select(h => $"\"{EscapeCsv(h)}\"")));

        foreach (var row in rows)
        {
            var fields = headers.Select(h => {
                var val = row.TryGetValue(h, out var v) ? v?.ToString() ?? "" : "";
                return $"\"{EscapeCsv(val)}\"";
            });
            sb.AppendLine(string.Join(",", fields));
        }

        return sb.ToString();
    }

    public static string ExportToJson(object data)
    {
        return JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true });
    }

    public static string ExportToMarkdown(string title, IEnumerable<string> headers, IEnumerable<IEnumerable<string>> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# {title}");
        sb.AppendLine();

        var headerList = headers.ToList();
        sb.AppendLine("| " + string.Join(" | ", headerList) + " |");
        sb.AppendLine("| " + string.Join(" | ", headerList.Select(_ => "---")) + " |");

        foreach (var row in rows)
        {
            sb.AppendLine("| " + string.Join(" | ", row.Select(r => r.Replace("|", "\\|"))) + " |");
        }

        return sb.ToString();
    }

    public static string ExportToHtml(string title, IEnumerable<string> headers, IEnumerable<IEnumerable<string>> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html>");
        sb.AppendLine("<html>");
        sb.AppendLine("<head>");
        sb.AppendLine($"<title>{title}</title>");
        sb.AppendLine("<style>");
        sb.AppendLine("body { font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, Helvetica, Arial, sans-serif; margin: 30px; background-color: #f9f9fb; color: #333; }");
        sb.AppendLine("h1 { color: #111; border-bottom: 2px solid #eaecef; padding-bottom: 10px; }");
        sb.AppendLine("table { width: 100%; border-collapse: collapse; margin-top: 20px; background-color: #fff; box-shadow: 0 1px 3px rgba(0,0,0,0.1); border-radius: 4px; overflow: hidden; }");
        sb.AppendLine("th, td { padding: 12px 15px; text-align: left; border-bottom: 1px solid #eaecef; }");
        sb.AppendLine("th { background-color: #f6f8fa; font-weight: 600; color: #586069; }");
        sb.AppendLine("tr:hover { background-color: #fcfcfc; }");
        sb.AppendLine("</style>");
        sb.AppendLine("</head>");
        sb.AppendLine("<body>");
        sb.AppendLine($"<h1>{title}</h1>");
        sb.AppendLine("<table>");
        
        // Headers
        sb.AppendLine("<thead><tr>");
        foreach (var header in headers)
        {
            sb.AppendLine($"<th>{HtmlEncode(header)}</th>");
        }
        sb.AppendLine("</tr></thead>");

        // Rows
        sb.AppendLine("<tbody>");
        foreach (var row in rows)
        {
            sb.AppendLine("<tr>");
            foreach (var cell in row)
            {
                sb.AppendLine($"<td>{HtmlEncode(cell)}</td>");
            }
            sb.AppendLine("</tr>");
        }
        sb.AppendLine("</tbody>");

        sb.AppendLine("</table>");
        sb.AppendLine("</body>");
        sb.AppendLine("</html>");

        return sb.ToString();
    }

    private static string EscapeCsv(string val)
    {
        return val.Replace("\"", "\"\"");
    }

    private static string HtmlEncode(string val)
    {
        if (string.IsNullOrEmpty(val)) return "";
        return val.Replace("&", "&amp;")
                  .Replace("<", "&lt;")
                  .Replace(">", "&gt;")
                  .Replace("\"", "&quot;")
                  .Replace("'", "&#x27;");
    }
}
