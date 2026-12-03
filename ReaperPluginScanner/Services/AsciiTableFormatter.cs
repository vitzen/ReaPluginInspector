using System.Text;
using ReaperPluginScanner.Models;

namespace ReaperPluginScanner.Services;

public static class AsciiTableFormatter
{
    public static string Format(List<string> headers, List<List<string>> rows, int[]? columnWidths = null)
    {
        if (headers.Count == 0) return string.Empty;

        var widths = columnWidths ?? CalculateWidths(headers, rows);

        var sb = new StringBuilder();
        sb.AppendLine(CreateSeparator(widths));
        sb.AppendLine(CreateRow(headers, widths));
        sb.AppendLine(CreateSeparator(widths));

        foreach (var row in rows)
            sb.AppendLine(CreateRow(row, widths));

        sb.AppendLine(CreateSeparator(widths));
        return sb.ToString();
    }

    public static string FormatPluginTable(string title, List<PluginUsageInfo> plugins)
    {
        var sb = new StringBuilder();
        sb.AppendLine(title);
        sb.AppendLine(new string('=', title.Length));

        var headers = new List<string> { "Плагин", "Тип", "Кол-во", "Дорожки" };
        var rows = new List<List<string>>();

        foreach (var p in plugins)
        {
            rows.Add(new List<string>
            {
                Wrap(p.Name, 40),
                p.Type,
                p.Count.ToString(),
                string.Join("; ", p.Tracks)
            });
        }

        sb.AppendLine(Format(headers, rows, new[] { 42, 10, 8, 60 }));
        sb.AppendLine();
        return sb.ToString();
    }

    public static string FormatReposTable(string title, List<ReaPackRepoInfo> repos)
    {
        var sb = new StringBuilder();
        sb.AppendLine(title);
        sb.AppendLine(new string('=', title.Length));

        var headers = new List<string> { "Репозиторий", "URL index.xml" };
        var rows = new List<List<string>>();

        foreach (var r in repos)
            rows.Add(new List<string> { Wrap(r.Name, 40), r.IndexUrl });

        sb.AppendLine(Format(headers, rows, new[] { 42, 80 }));
        sb.AppendLine();
        return sb.ToString();
    }

    private static int[] CalculateWidths(List<string> headers, List<List<string>> rows)
    {
        var widths = new int[headers.Count];
        for (var i = 0; i < headers.Count; i++)
            widths[i] = headers[i].Length;

        foreach (var row in rows)
        {
            for (var i = 0; i < row.Count && i < widths.Length; i++)
                if (row[i].Length > widths[i])
                    widths[i] = row[i].Length;
        }

        return widths;
    }

    private static string CreateSeparator(int[] widths)
    {
        var sb = new StringBuilder("+");
        foreach (var w in widths)
        {
            sb.Append(new string('-', w + 2));
            sb.Append('+');
        }
        return sb.ToString();
    }

    private static string CreateRow(List<string> values, int[] widths)
    {
        var sb = new StringBuilder("|");
        for (var i = 0; i < widths.Length; i++)
        {
            var value = i < values.Count ? values[i] : string.Empty;
            sb.Append(' ');
            sb.Append(value.PadRight(widths[i]));
            sb.Append(" |");
        }
        return sb.ToString();
    }

    private static string Wrap(string text, int maxLength)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        if (text.Length <= maxLength) return text;
        return text[..maxLength] + "…";
    }
}
