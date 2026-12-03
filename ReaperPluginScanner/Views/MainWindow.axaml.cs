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

        var reaperResourcePath = GetReaperResourcePath();
        reaPackResolver.Initialize(reaperResourcePath);

        DataContext = new MainWindowViewModel(rppParser, reaPackResolver, reportExporter, this);

        InitializeComponent();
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
}
