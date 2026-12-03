# INSTRUCTIONS.md

Настройка проекта YTVideoDownloader (Avalonia). Информация собрана для переноса в новый проект. Репозиторий не修фицируется.

## 1. Среда и целевые фреймворки

| Параметр | Значение |
|---|---|
| ОС / среда | macOS (darwin), Rider |
| .NET SDK | 10.0.400 (`global.json`, `rollForward: latestFeature`) |
| TargetFramework (главный проект) | `net10.0` |
| TargetFramework (тесты) | `net10.0` |
| OutputType | `WinExe` |
| Nullable | `enable` |
| Язык | C# (под .NET 10) |
| Рабочая директория проекта | `YTVideoDownloader/YTVideoDownloader/` |

Файл `global.json` фиксирует SDK 10.0.400 — при переносе в новый проект желательно скопировать его, иначе может подтянуться другой SDK.

## 2. Настройки csproj (`YTVideoDownloader/YTVideoDownloader.csproj`)

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>WinExe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ApplicationIcon>Assets\app-icon.ico</ApplicationIcon>
    <ApplicationManifest>app.manifest</ApplicationManifest>
    <RuntimeIdentifiers>win-x64;osx-x64;osx-arm64;linux-x64;linux-arm64</RuntimeIdentifiers>
    <PublishReadyToRun>true</PublishReadyToRun>
    <PublishSingleFile>false</PublishSingleFile>
    <AssemblyTitle>YT Video Downloader</AssemblyTitle>
  </PropertyGroup>

  <PropertyGroup Condition="'$(OS)' == 'Windows_NT'">
    <DefineConstants>$(DefineConstants);WINDOWS</DefineConstants>
  </PropertyGroup>

  <ItemGroup>
    <Folder Include="Models\" />
    <AvaloniaResource Include="Assets\**" />
  </ItemGroup>

  <ItemGroup>
    <PackageReference Include="Avalonia" Version="12.1.2" />
    <PackageReference Include="Avalonia.Desktop" Version="12.1.2" />
    <PackageReference Include="Avalonia.Themes.Fluent" Version="12.1.2" />
    <PackageReference Include="Avalonia.Fonts.Inter" Version="12.1.2" />
    <PackageReference Include="AvaloniaUI.DiagnosticsSupport" Version="2.2.3">
      <IncludeAssets Condition="'$(Configuration)' != 'Debug'">None</IncludeAssets>
      <PrivateAssets Condition="'$(Configuration)' != 'Debug'">All</PrivateAssets>
    </PackageReference>
    <PackageReference Include="CommunityToolkit.Mvvm" Version="8.4.2" />
    <PackageReference Include="Microsoft.Extensions.DependencyInjection" Version="10.0.12" />
    <PackageReference Include="Velopack" Version="1.2.0" Condition="'$(OS)' == 'Windows_NT'" />
  </ItemGroup>
</Project>
```

Особенности:
- **`RuntimeIdentifiers`** указаны все платформы — нужно для кроссплатформенной публикации (Windows/macOS/Linux).
- **`WINDOWS` define** добавляется только на Windows; в `Program.cs` под ним подключается Velopack.
- **`AvaloniaResource Include="Assets\**"`** — иконочные ресурсы включаются как AvaloniaResource.
- Нет `Directory.Build.props` и нет `Directory.Packages.props` — версии пакетов жёстко прописаны в каждом csproj.

## 3. NuGet-пакеты (основной проект)

| Пакет | Версия | Назначение |
|---|---|---|
| Avalonia | 12.1.2 | Ядро фреймворка |
| Avalonia.Desktop | 12.1.2 | Десктоп-бэкенд (ClassicDesktopLifetime) |
| Avalonia.Themes.Fluent | 12.1.2 | Тема Fluent |
| Avalonia.Fonts.Inter | 12.1.2 | Шрифт Inter |
| AvaloniaUI.DiagnosticsSupport | 2.2.3 | Диагностика только в Debug |
| CommunityToolkit.Mvvm | 8.4.2 | MVVM |
| Microsoft.Extensions.DependencyInjection | 10.0.12 | DI-контейнер |
| Velopack | 1.2.0 | Только Windows, обновления приложения |

Тестовый проект использует `Avalonia.Headless 12.1.2`.

**Версия Avalonia сквозная: 12.1.2** — все Avalonia-пакеты одинаковой версии. Смешивание версий в Avalonia 12 ломает сборку/запуск.

## 4. Точка входа (`YTVideoDownloader/Program.cs`)

```csharp
using Avalonia;
using System;

#if WINDOWS
using Velopack;
#endif

namespace YTVideoDownloader;

sealed class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
#if WINDOWS
        VelopackApp.Build().Run();
#endif
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
```

- `[STAThread]` — обязателен для Avalonia desktop.
- `StartWithClassicDesktopLifetime(args)` — классический desktop-цикл (основное окно создаётся в `App`).
- `UsePlatformDetect()` — автоматический выбор платформы (Windows/macOS/Linux).
- `LogToTrace()` — логи только в Trace (консоль не используется).
- Velopack на Windows вызывается **до** запуска Avalonia и блокирует поток до завершения.

## 5. Жизненный цикл и главное окно (`App.axaml` / `App.axaml.cs`)

`App.axaml`:
- `RequestedThemeVariant="Default"` (follows system)
- `<FluentTheme />` — стиль
- `<local:ViewLocator />` —デーта-темплейт
- Нативное меню (About / Preferences)

`App.axaml.cs`:
- `Initialize()` → `AvaloniaXamlLoader.Load(this)`
- **Главное окно создаётся в `OnFrameworkInitializationCompleted()`**:

```csharp
public override async void OnFrameworkInitializationCompleted()
{
    if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
    {
        // ... DI, настройка языка, проверка обновлений ...
        var updateWindow = new UpdateWindow(componentUpdateService, settingsService);
        desktop.MainWindow = updateWindow;
        updateWindow.Show();
        await vm.RunUpdateCheckAsync(forceUpdate);
        // ...
        var mainWindow = new MainWindow(ytDlpService, browserService, settingsService);
        desktop.MainWindow = mainWindow;
        mainWindow.Show();
        updateWindow.Close();
    }
    base.OnFrameworkInitializationCompleted();
}
```

**Важная особенность:** главное окно (`MainWindow`) не вызывается напрямую из `Main`, а создаётся асинхронно в `OnFrameworkInitializationCompleted` **после** `UpdateWindow`. Если в этом методе вылетит исключение (ошибка DI, загрузка настроек, проверка обновлений), `MainWindow` так и не откроется, хотя приложение вроде как запустилось.

## 6. Ресурсы и сборка XAML

- Views и App — `.axaml` файлы компилируются автоматически целями пакета Avalonia (XamlIl), дополнительных настроек в csproj для этого не нужно.
- `Assets\**` подключены как `AvaloniaResource` (иконка окна `/Assets/app-icon.png`).
- `app.manifest` — только для Windows (прозрачность окон и embedded controls).

## 7. Что переносить в новый проект — чек-лист

1. `global.json` с SDK 10.0.400 (чтобы не stieß на другой .NET).
2. В csproj: `Sdk="Microsoft.NET.Sdk"`, `OutputType WinExe`, `TargetFramework net10.0`, `Nullable enable`, `RuntimeIdentifiers` для всех нужных ОС.
3. Пакеты Avalonia **все одной версией 12.1.2**: `Avalonia`, `Avalonia.Desktop`, `Avalonia.Themes.Fluent`, `Avalonia.Fonts.Inter`. Plus `AvaloniaUI.DiagnosticsSupport` (Debug-only).
4. `Program.cs`: `[STAThread]`, `AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().LogToTrace()`, `StartWithClassicDesktopLifetime(args)`.
5. `App.axaml.cs`: `partial class App : Application`, `Initialize()` с `AvaloniaXamlLoader.Load(this)`, создание окна в `OnFrameworkInitializationCompleted`.
6. `App.axaml`: `xmlns="https://github.com/avaloniaui"`, `<FluentTheme />`, `<Application.DataTemplates>`.
7. Если нужен Velopack — только под Windows, с `DefineConstants WINDOWS` в csproj и `#if WINDOWS` в коде.

## 8. Типичные причины, почему не открывается главное окно (применимо к новому проекту)

| Причина | Что проверить |
|---|---|
| **Не тот lifetime** | Должен быть `StartWithClassicDesktopLifetime` (не `StartWithAvaloniaApp` / не mobile lifetime). |
| **Нет `UsePlatformDetect()`** | Без него Avalonia не подтянет нужный platform-бэкенд. |
| **Смешаны версии Avalonia** | Все `Avalonia.*` пакеты должны быть одинаковой версии (12.1.2 здесь). |
| **Отсутствует `Avalonia.Desktop`** | Нужен для классического desktop lifetime на всех ОС. |
| **`.axaml` не компилируется** | Убедиться, что установлен пакет `Avalonia` и SDK-style проект; файлы View должны быть `AvaloniaResource` (по умолчанию Avalonia цели обрабатывают `.axaml`). |
| **Исключение в `OnFrameworkInitializationCompleted`** | Если вылетает до `desktop.MainWindow = ...; mainWindow.Show();` — окно не покажется. Посмотреть логи через `LogToTrace()` / отладчик. |
| **Не указано `desktop.MainWindow` перед `Show()`** | Установка `MainWindow` обязательна перед `Show()`. |
| **Отсутствует `[STAThread]`** | На Windows и macOS может привести к нестабильности или отсутствию окна. |
| **App не `partial` или нет `InitializeComponent`/`AvaloniaXamlLoader.Load`** | XAML не загрузится, `App` упадёт тихо. |

В этом проекте главное окно запускается **через UpdateWindow** — при переносе убедитесь, что либо копируете эту цепочку полностью, либо упрощаете её (прямо `desktop.MainWindow = new MainWindow(...); mainWindow.Show();`), чтобы исключить точку отказа в `OnFrameworkInitializationCompleted`.
