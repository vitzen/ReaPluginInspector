using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using ReaperPluginScanner.Services;
using ReaperPluginScanner.Services.Interfaces;
using ReaperPluginScanner.ViewModels;
using System.Runtime.InteropServices;

namespace ReaperPluginScanner.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        var rppParser = new RppParserService() as IRppParserService;
        var reaPackResolver = new ReaPackResolverService() as IReaPackResolverService;
        var reportExporter = new ReportExporterService() as IReportExporterService;

        // Инициализируем ReaPack резолвер с путем к ресурсам REAPER
        var reaperResourcePath = GetReaperResourcePath();
        reaPackResolver.Initialize(reaperResourcePath);

        DataContext = new MainWindowViewModel(rppParser, reaPackResolver, reportExporter, this);

        InitializeComponent();

        // Drag-and-Drop файлов .rpp
        this.AddHandler(DragDrop.DropEvent, OnDrop);
    }

    private static string GetReaperResourcePath()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return RuntimeInformation.IsOSPlatform(OSPlatform.OSX)
            ? System.IO.Path.Combine(home, "Library", "Application Support", "REAPER")
            : RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
                ? System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "REAPER")
                : System.IO.Path.Combine(home, ".config", "REAPER");
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }

    private void OnDrop(object? sender, DragEventArgs e)
    {
        if (e.Data.Contains(DataFormats.FileNames))
        {
            var files = e.Data.Get(DataFormats.FileNames) as string[] ?? Array.Empty<string>();
            var viewModel = DataContext as MainWindowViewModel;
            if (viewModel == null) return;

            foreach (var file in files)
            {
                if (file.EndsWith(".rpp", StringComparison.OrdinalIgnoreCase))
                {
                    _ = viewModel.ScanProjectAsync(file);
                }
            }
        }
    }
}
