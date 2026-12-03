using System.Collections.ObjectModel;

namespace ReaperPluginScanner.Models;

public class ProjectScanResult
{
    public string ProjectPath { get; set; } = string.Empty;
    public string ProjectName { get; set; } = string.Empty;
    public string ProjectDirectory { get; set; } = string.Empty;
    public ScanMode Mode { get; set; }
    public ObservableCollection<PluginUsageInfo> MainPlugins { get; } = new();
    public ObservableCollection<PluginUsageInfo> JsPlugins { get; } = new();
    public ObservableCollection<ReaPackRepoInfo> ReaPackRepos { get; } = new();
    public ObservableCollection<ActionMarkerInfo> ActionMarkers { get; } = new();
    public int MainPluginCount => MainPlugins.Count;
    public int JsPluginCount => JsPlugins.Count;
    public int RepoCount => ReaPackRepos.Count;
    public int MarkerCount => ActionMarkers.Count;
}
