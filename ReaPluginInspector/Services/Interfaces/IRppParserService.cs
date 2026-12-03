using System.Collections.Generic;
using ReaPluginInspector.Models;

namespace ReaPluginInspector.Services.Interfaces;

public interface IRppParserService
{
    ProjectScanResult Parse(string projectPath, ScanMode mode);
    IEnumerable<string> GetSupportedExtensions();
}
