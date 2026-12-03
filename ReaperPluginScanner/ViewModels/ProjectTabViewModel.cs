using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using ReaperPluginScanner.Models;

namespace ReaperPluginScanner.ViewModels;

public partial class ProjectTabViewModel : ViewModelBase
{
    [ObservableProperty]
    private ProjectScanResult _result = new();

    public string ProjectName => _result.ProjectName;
    public string ProjectPath => _result.ProjectPath;
    public string ProjectDirectory => _result.ProjectDirectory;
    public ScanMode Mode => _result.Mode;
    public int MainPluginCount => _result.MainPluginCount;
    public int JsPluginCount => _result.JsPluginCount;
    public int RepoCount => _result.RepoCount;
    public int MarkerCount => _result.MarkerCount;

    public ObservableCollection<PluginUsageInfo> MainPlugins => _result.MainPlugins;
    public ObservableCollection<PluginUsageInfo> JsPlugins => _result.JsPlugins;
    public ObservableCollection<ReaPackRepoInfo> ReaPackRepos => _result.ReaPackRepos;
    public ObservableCollection<ActionMarkerInfo> ActionMarkers => _result.ActionMarkers;

    public ProjectTabViewModel(ProjectScanResult result)
    {
        _result = result;
        OnPropertyChanged(nameof(ProjectName));
        OnPropertyChanged(nameof(ProjectPath));
        OnPropertyChanged(nameof(ProjectDirectory));
        OnPropertyChanged(nameof(Mode));
        OnPropertyChanged(nameof(MainPluginCount));
        OnPropertyChanged(nameof(JsPluginCount));
        OnPropertyChanged(nameof(RepoCount));
        OnPropertyChanged(nameof(MarkerCount));
        OnPropertyChanged(nameof(MainPlugins));
        OnPropertyChanged(nameof(JsPlugins));
        OnPropertyChanged(nameof(ReaPackRepos));
        OnPropertyChanged(nameof(ActionMarkers));
    }

    public void Update(ProjectScanResult result)
    {
        _result = result;
        OnPropertyChanged(nameof(ProjectName));
        OnPropertyChanged(nameof(ProjectPath));
        OnPropertyChanged(nameof(ProjectDirectory));
        OnPropertyChanged(nameof(Mode));
        OnPropertyChanged(nameof(MainPluginCount));
        OnPropertyChanged(nameof(JsPluginCount));
        OnPropertyChanged(nameof(RepoCount));
        OnPropertyChanged(nameof(MarkerCount));
        OnPropertyChanged(nameof(MainPlugins));
        OnPropertyChanged(nameof(JsPlugins));
        OnPropertyChanged(nameof(ReaPackRepos));
        OnPropertyChanged(nameof(ActionMarkers));
    }
}
