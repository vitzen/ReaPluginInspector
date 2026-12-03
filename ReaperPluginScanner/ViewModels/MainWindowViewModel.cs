using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ReaperPluginScanner.Models;
using ReaperPluginScanner.Services.Interfaces;

namespace ReaperPluginScanner.ViewModels;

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

    private readonly ObservableCollection<PluginUsageInfo> _selectedProjectMainPlugins = new();
    private readonly ObservableCollection<PluginUsageInfo> _selectedProjectJsPlugins = new();
    private readonly ObservableCollection<ReaPackRepoInfo> _selectedProjectReaPackRepos = new();
    private readonly ObservableCollection<ActionMarkerInfo> _selectedProjectActionMarkers = new();

    public ObservableCollection<PluginUsageInfo> SelectedProjectMainPlugins => _selectedProjectMainPlugins;
    public ObservableCollection<PluginUsageInfo> SelectedProjectJsPlugins => _selectedProjectJsPlugins;
    public ObservableCollection<ReaPackRepoInfo> SelectedProjectReaPackRepos => _selectedProjectReaPackRepos;
    public ObservableCollection<ActionMarkerInfo> SelectedProjectActionMarkers => _selectedProjectActionMarkers;

    [ObservableProperty]
    private string? _selectedProjectName;

    [ObservableProperty]
    private string? _selectedProjectPath;

    partial void OnSelectedProjectChanged(ProjectTabViewModel? value)
    {
        _selectedProjectMainPlugins.Clear();
        _selectedProjectJsPlugins.Clear();
        _selectedProjectReaPackRepos.Clear();
        _selectedProjectActionMarkers.Clear();

        if (value != null)
        {
            foreach (var item in value.MainPlugins)
                _selectedProjectMainPlugins.Add(item);
            foreach (var item in value.JsPlugins)
                _selectedProjectJsPlugins.Add(item);
            foreach (var item in value.ReaPackRepos)
                _selectedProjectReaPackRepos.Add(item);
            foreach (var item in value.ActionMarkers)
                _selectedProjectActionMarkers.Add(item);
        }

        SelectedProjectName = value?.ProjectName;
        SelectedProjectPath = value?.ProjectPath;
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
            StatusMessage = "Открытие диалога выбора файла...";
            var dialog = new OpenFileDialog
            {
                Title = "Выберите REAPER проект (.rpp)",
                AllowMultiple = false
            };
            dialog.Filters.Add(new FileDialogFilter
            {
                Name = "REAPER Project Files",
                Extensions = { "rpp" }
            });

            var result = await dialog.ShowAsync(_ownerWindow);
            StatusMessage = $"Диалог вернул: {(result == null ? "null" : result.Length + " файлов")}";

            if (result != null && result.Length > 0)
            {
                await ScanProjectAsync(result[0]);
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
            var repos = _reaperPackResolver.ResolveAll(jsPaths).ToList();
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
    private void ExportReport()
    {
        if (Projects.Count == 0)
        {
            StatusMessage = "Нет проектов для экспорта.";
            return;
        }

        foreach (var vm in Projects)
        {
            if (vm.Mode == ScanMode.AllPlugins)
                _reportExporter.ExportAllPluginsReport(vm.Result);
            else
                _reportExporter.ExportJsPluginsReport(vm.Result);
        }

        StatusMessage = $"Отчёты экспортированы для {Projects.Count} проектов.";
    }

    [RelayCommand]
    private void Clear()
    {
        Projects.Clear();
        SelectedProject = null;
        StatusMessage = "Очищено.";
    }
}
