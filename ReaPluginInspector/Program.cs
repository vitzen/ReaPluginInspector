using System;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using ReaPluginInspector;
using ReaPluginInspector.Views;

sealed class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();
}
