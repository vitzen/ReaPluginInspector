using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace ReaperPluginScanner;

public partial class App : Application
{
    public App()
    {
        ApplicationLifetime = new ClassicDesktopStyleApplicationLifetime();
    }

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();
}
