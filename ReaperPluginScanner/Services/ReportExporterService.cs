using System.Text;
using ReaperPluginScanner.Models;
using ReaperPluginScanner.Services.Interfaces;

namespace ReaperPluginScanner.Services;

public sealed class ReportExporterService : IReportExporterService
{
    private static readonly Encoding Utf8Bom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);

    public void ExportAllPluginsReport(ProjectScanResult result)
    {
        var dir = result.ProjectDirectory;
        var filePath = System.IO.Path.Combine(dir, "_All_Plugins_Report.txt");
        var sb = new StringBuilder();

        sb.AppendLine($"REAPER Project Plugin Report");
        sb.AppendLine($"Project: {result.ProjectName}");
        sb.AppendLine($"Path: {result.ProjectPath}");
        sb.AppendLine($"Scan Mode: All Plugins");
        sb.AppendLine($"Generated: {System.DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine();

        // Основные плагины
        sb.AppendLine(AsciiTableFormatter.FormatPluginTable(
            "MAIN PLUGINS (VST / VST3 / AU / CLAP)", result.MainPlugins.ToList()));

        // JS-плагины
        sb.AppendLine(AsciiTableFormatter.FormatPluginTable(
            "JS PLUGINS (JSFX)", result.JsPlugins.ToList()));

        // ReaPack репозитории
        sb.AppendLine("REAPACK REPOSITORIES FOR THIS PROJECT");
        sb.AppendLine(new string('=', 42));
        var repoRows = new List<List<string>>();
        foreach (var r in result.ReaPackRepos)
            repoRows.Add(new List<string> { r.Name, r.IndexUrl });
        sb.AppendLine(AsciiTableFormatter.Format(
            new List<string> { "Репозиторий", "URL index.xml" }, repoRows, new[] { 42, 80 }));
        sb.AppendLine();

        // Справочник всех глобальных репозиториев будет добавлен вызывающим кодом
        sb.AppendLine();
        sb.AppendLine("End of report.");

        WriteFile(filePath, sb.ToString());
    }

    public void ExportJsPluginsReport(ProjectScanResult result)
    {
        var dir = result.ProjectDirectory;
        var filePath = System.IO.Path.Combine(dir, "_JS_Plugins_and_Repos_Report.txt");
        var sb = new StringBuilder();

        sb.AppendLine($"REAPER JS Plugin & ReaPack Report");
        sb.AppendLine($"Project: {result.ProjectName}");
        sb.AppendLine($"Path: {result.ProjectPath}");
        sb.AppendLine($"Scan Mode: Only JS Plugins");
        sb.AppendLine($"Generated: {System.DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine();

        sb.AppendLine(AsciiTableFormatter.FormatPluginTable(
            "JS PLUGINS (JSFX)", result.JsPlugins.ToList()));

        sb.AppendLine("REAPACK REPOSITORIES");
        sb.AppendLine(new string('=', 42));
        var repoRows = new List<List<string>>();
        foreach (var r in result.ReaPackRepos)
            repoRows.Add(new List<string> { r.Name, r.IndexUrl });
        sb.AppendLine(AsciiTableFormatter.Format(
            new List<string> { "Репозиторий", "URL index.xml" }, repoRows, new[] { 42, 80 }));
        sb.AppendLine();
        sb.AppendLine("End of report.");

        WriteFile(filePath, sb.ToString());
    }

    public void ExportGlobalSummary(IEnumerable<ProjectScanResult> results, string? outputPath = null)
    {
        var dir = outputPath ?? System.IO.Path.GetDirectoryName(results.FirstOrDefault()?.ProjectPath)
                  ?? Environment.CurrentDirectory;
        var filePath = System.IO.Path.Combine(dir, "_Global_Projects_Summary.txt");
        var sb = new StringBuilder();

        sb.AppendLine($"GLOBAL PROJECTS SUMMARY");
        sb.AppendLine($"Generated: {System.DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine();

        var headers = new List<string> { "Проект", "Основных плагинов", "JS-плагинов", "Репозиториев", "Маркеров" };
        var rows = new List<List<string>>();

        foreach (var r in results)
        {
            rows.Add(new List<string>
            {
                r.ProjectName,
                r.MainPluginCount.ToString(),
                r.JsPluginCount.ToString(),
                r.RepoCount.ToString(),
                r.MarkerCount.ToString()
            });
        }

        sb.AppendLine(AsciiTableFormatter.Format(headers, rows, new[] { 40, 18, 14, 14, 12 }));
        sb.AppendLine();
        sb.AppendLine("End of summary.");

        WriteFile(filePath, sb.ToString());
    }

    private static void WriteFile(string filePath, string content)
    {
        var dir = System.IO.Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(dir) && !System.IO.Directory.Exists(dir))
            System.IO.Directory.CreateDirectory(dir);

        System.IO.File.WriteAllText(filePath, content, Utf8Bom);
    }
}
