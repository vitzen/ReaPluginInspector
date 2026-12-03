using ReaperPluginScanner.Models;

namespace ReaperPluginScanner.Services.Interfaces;

public interface IReportExporterService
{
    void ExportAllPluginsReport(ProjectScanResult result);
    void ExportJsPluginsReport(ProjectScanResult result);
    void ExportGlobalSummary(IEnumerable<ProjectScanResult> results, string? outputPath = null);
}
