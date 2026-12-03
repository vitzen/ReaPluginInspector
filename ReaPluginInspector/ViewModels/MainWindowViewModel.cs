using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ReaPluginInspector.Models;
using ReaPluginInspector.Services.Interfaces;

namespace ReaPluginInspector.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    private readonly IRppParserService _rppParser;
    private readonly IReaPackResolverService _reaperPackResolver;
    private readonly IReportExporterService _reportExporter;
    private readonly Window _ownerWindow;

    [ObservableProperty]
    private ObservableCollection<ProjectTabViewModel> _projects = new();

    [ObservableProperty]
    private ProjectTabViewModel? _selectedProject;

    [ObservableProperty]
    private ObservableCollection<PluginUsageInfo>? _selectedProjectMainPlugins = new();

    [ObservableProperty]
    private ObservableCollection<PluginUsageInfo>? _selectedProjectJsPlugins = new();

    [ObservableProperty]
    private ObservableCollection<ReaPackRepoInfo>? _selectedProjectReaPackRepos = new();

    [ObservableProperty]
    private ObservableCollection<ActionMarkerInfo>? _selectedProjectActionMarkers = new();

    [ObservableProperty]
    private string? _selectedProjectName;

    [ObservableProperty]
    private string? _selectedProjectPath;

    partial void OnSelectedProjectChanged(ProjectTabViewModel? value)
    {
        System.Console.WriteLine($"[DEBUG] OnSelectedProjectChanged called, value is null: {value == null}");
        if (value != null)
        {
            System.Console.WriteLine($"[DEBUG] Project: {value.ProjectName}, MainPlugins: {value.MainPlugins.Count}, JsPlugins: {value.JsPlugins.Count}, Repos: {value.ReaPackRepos.Count}, Markers: {value.ActionMarkers.Count}");
        }

        SelectedProjectMainPlugins = value?.MainPlugins != null
            ? new ObservableCollection<PluginUsageInfo>(value.MainPlugins)
            : new ObservableCollection<PluginUsageInfo>();
        SelectedProjectJsPlugins = value?.JsPlugins != null
            ? new ObservableCollection<PluginUsageInfo>(value.JsPlugins)
            : new ObservableCollection<PluginUsageInfo>();
        SelectedProjectReaPackRepos = value?.ReaPackRepos != null
            ? new ObservableCollection<ReaPackRepoInfo>(value.ReaPackRepos)
            : new ObservableCollection<ReaPackRepoInfo>();
        SelectedProjectActionMarkers = value?.ActionMarkers != null
            ? new ObservableCollection<ActionMarkerInfo>(value.ActionMarkers)
            : new ObservableCollection<ActionMarkerInfo>();
        SelectedProjectName = value?.ProjectName;
        SelectedProjectPath = value?.ProjectPath;

        System.Console.WriteLine($"[DEBUG] After assignment: MainPlugins count = {SelectedProjectMainPlugins?.Count}, JsPlugins count = {SelectedProjectJsPlugins?.Count}");
    }

    [ObservableProperty]
    private List<string> _scanModes = new() { "Все плагины", "Только JS" };

    [ObservableProperty]
    private string _selectedScanMode = "Все плагины";

    [ObservableProperty]
    private string _statusMessage = "Готово";

    [ObservableProperty]
    private bool _isScanning;

    public MainWindowViewModel(
        IRppParserService rppParser,
        IReaPackResolverService reaperPackResolver,
        IReportExporterService reportExporter,
        Window ownerWindow)
    {
        _rppParser = rppParser;
        _reaperPackResolver = reaperPackResolver;
        _reportExporter = reportExporter;
        _ownerWindow = ownerWindow;
    }

    partial void OnSelectedScanModeChanged(string value)
    {
    }

    [RelayCommand]
    private async Task AddProject()
    {
        try
        {
            var files = await _ownerWindow.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Выберите REAPER проект (.rpp)",
                AllowMultiple = false,
                FileTypeFilter = new[]
                {
                    new FilePickerFileType("REAPER Project Files")
                    {
                        Patterns = new[] { "*.rpp" }
                    }
                }
            });

            if (files.Count > 0)
            {
                var localPath = files[0].TryGetLocalPath();
                if (localPath != null)
                {
                    await ScanProjectAsync(localPath);
                }
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"Ошибка AddProject: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task ScanFolderAsync(string? folderPath)
    {
        if (string.IsNullOrWhiteSpace(folderPath)) return;
        var files = Directory.GetFiles(folderPath, "*.rpp", SearchOption.AllDirectories)
            .Where(f => !f.EndsWith(".bak", System.StringComparison.OrdinalIgnoreCase))
            .ToList();
        foreach (var file in files)
            await ScanProjectAsync(file);
        StatusMessage = $"Просканировано проектов: {files.Count}";
    }

    internal async Task ScanProjectAsync(string filePath)
    {
        if (!File.Exists(filePath)) return;

        IsScanning = true;
        StatusMessage = $"Сканирование: {Path.GetFileName(filePath)}";

        try
        {
            var mode = SelectedScanMode == "Все плагины" ? ScanMode.AllPlugins : ScanMode.OnlyJsPlugins;
            var result = await Task.Run(() => _rppParser.Parse(filePath, mode));

            var jsPaths = result.JsPlugins.Select(p => p.Path).Where(p => !string.IsNullOrEmpty(p));
            System.Console.WriteLine($"[DEBUG] JS plugin paths: {string.Join(", ", jsPaths)}");
            var repos = _reaperPackResolver.ResolveAll(jsPaths).ToList();
            System.Console.WriteLine($"[DEBUG] Found repos: {repos.Count}");
            foreach (var repo in repos)
                System.Console.WriteLine($"[DEBUG]   Repo: {repo.Name} -> {repo.IndexUrl}");
            foreach (var repo in repos)
            {
                if (!result.ReaPackRepos.Any(r => r.Name.Equals(repo.Name, StringComparison.OrdinalIgnoreCase)))
                    result.ReaPackRepos.Add(repo);
            }

            Dispatcher.UIThread.Post(() =>
            {
                var vm = new ProjectTabViewModel(result);
                Projects.Add(vm);
                SelectedProject = vm;
                System.Console.WriteLine($"[DEBUG] ReaPackRepos count: {result.ReaPackRepos.Count}, JsPlugins count: {result.JsPlugins.Count}");
                foreach (var repo in result.ReaPackRepos)
                    System.Console.WriteLine($"[DEBUG] Repo: {repo.Name} -> {repo.IndexUrl}");
                StatusMessage = $"Добавлен проект: {vm.ProjectName} (всего проектов: {Projects.Count}, плагинов: {vm.MainPluginCount}, JS: {vm.JsPluginCount}, репозиториев: {vm.RepoCount}, маркеров: {vm.MarkerCount})";
            });
        }
        catch (Exception ex)
        {
            Dispatcher.UIThread.Post(() =>
            {
                StatusMessage = $"Ошибка сканирования: {ex.Message}";
            });
        }
        finally
        {
            Dispatcher.UIThread.Post(() => IsScanning = false);
        }
    }

    [RelayCommand]
    private async Task ExportReport()
    {
        if (Projects.Count == 0)
        {
            StatusMessage = "Нет проектов для экспорта.";
            return;
        }

        try
        {
            var file = await _ownerWindow.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Сохранить отчёт",
                DefaultExtension = "txt",
                FileTypeChoices = new[]
                {
                    new FilePickerFileType("Текстовый файл")
                    {
                        Patterns = new[] { "*.txt" }
                    }
                }
            });

            if (file == null) return;

            var localPath = file.TryGetLocalPath();
            if (localPath == null)
            {
                StatusMessage = "Не удалось определить путь сохранения.";
                return;
            }

            foreach (var vm in Projects)
            {
                if (vm.Mode == ScanMode.AllPlugins)
                    _reportExporter.ExportAllPluginsReport(vm.Result, localPath);
                else
                    _reportExporter.ExportJsPluginsReport(vm.Result, localPath);
            }

            StatusMessage = $"Отчёты экспортированы: {localPath}";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Ошибка экспорта: {ex.Message}";
        }
    }

    [RelayCommand]
    private void Clear()
    {
        Projects.Clear();
        SelectedProject = null;
        StatusMessage = "Очищено.";
    }
}
