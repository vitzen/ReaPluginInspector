using System.Collections.Generic;
using ReaperPluginScanner.Models;

namespace ReaperPluginScanner.Services.Interfaces;

public interface IRppParserService
{
    ProjectScanResult Parse(string projectPath, ScanMode mode);
    IEnumerable<string> GetSupportedExtensions();
}
