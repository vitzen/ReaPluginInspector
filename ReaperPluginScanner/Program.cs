using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using ReaperPluginScanner;
using ReaperPluginScanner.Views;

var appBuilder = App.BuildAvaloniaApp();
var evt = new System.Threading.ManualResetEventSlim();
appBuilder.Start((app, args) =>
{
    if (app.ApplicationLifetime is ClassicDesktopStyleApplicationLifetime desktop)
    {
        desktop.MainWindow = new MainWindow();
        desktop.MainWindow.Show();
        desktop.MainWindow.Activate();
        evt.Set();
    }
}, args);
evt.Wait();
