using ReaPluginInspector.Models;

namespace ReaPluginInspector.Services.Interfaces;

public interface IReportExporterService
{
    void ExportAllPluginsReport(ProjectScanResult result, string filePath);
    void ExportJsPluginsReport(ProjectScanResult result, string filePath);
    void ExportGlobalSummary(IEnumerable<ProjectScanResult> results, string? outputPath = null);
}
