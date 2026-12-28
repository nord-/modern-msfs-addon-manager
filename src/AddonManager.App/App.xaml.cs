using System.Diagnostics;
using System.Windows;
using AddonManager.App.Session;
using AddonManager.App.Startup;
using AddonManager.App.Thumbnails;
using AddonManager.App.ViewModels;
using AddonManager.Infrastructure;
using AddonManager.Sim2020;
using Microsoft.Win32;
using Wpf.Ui.Appearance;

namespace AddonManager.App;

/// <summary>The WPF application: single instance, then the session, the view models and the window.</summary>
public partial class App : Application
{
    private SingleInstance? guard;
    private AppSession? session;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // WPF-UI otherwise takes the accent (switch, drop border) from the Windows setting; fix it to the status green so the look is the same everywhere.
        ApplicationAccentColorManager.Apply(System.Windows.Media.Color.FromRgb(0x30, 0xA4, 0x6C), ApplicationTheme.Dark);

        // An exception on the UI thread would otherwise end the process without a word. Writes no file.
        DispatcherUnhandledException += (_, args) =>
        {
            args.Handled = true;
            MessageBox.Show($"Something went wrong: {args.Exception.Message}", "Modern MSFS Addon Manager");
            Shutdown();
        };

        try
        {
            guard = SingleInstance.AcquireOrSignal(SingleInstance.AppName, BringToFront);
        }
        catch (UnauthorizedAccessException)
        {
            MessageBox.Show("Modern MSFS Addon Manager is already running as administrator. Close it there first, or start this one as administrator too.", "Modern MSFS Addon Manager");
        }

        if (guard is null)
        {
            Shutdown();
            return;
        }

        var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify);
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify);
        var databaseFile = AppStartup.DatabaseFile(e.Args);
        session = new AppSession(() => AppServices.Open(databaseFile), () => InstallLocator.Locate(roaming, local), AppPaths.GsxProfileFolder);

        Action<Action> post = action => Dispatcher.InvokeAsync(action);
        var thumbnails = new ThumbnailCache();
        var services = new DialogServices(
            (caption, text, defaultNo) => ((MainWindow)MainWindow).ConfirmAsync(caption, text, defaultNo),
            thumbnails.LoadAsync,
            PickImage,
            url => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }));
        var main = new MainViewModel(session, post, services, SimBriefClient.Create().GetLatestAsync);
        var firstRun = new FirstRunViewModel(session, post, PickFolder);
        var settings = new SettingsViewModel(session, post, PickFolder, services.Confirm);

        // Beside the database file, so --data-dir covers WebView2's data and the window's place too.
        var dataFolder = Path.GetDirectoryName(Path.GetFullPath(databaseFile))!;
        MainWindow = new MainWindow(main, firstRun, settings, Path.Combine(dataFolder, "WebView2"), Path.Combine(dataFolder, "window.json"), services.OpenLink);
        MainWindow.Show();
        _ = session.StartAsync();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        session?.Dispose();
        guard?.Dispose();
        base.OnExit(e);
    }

    private static string? PickFolder()
    {
        var dialog = new OpenFolderDialog();
        return dialog.ShowDialog() == true ? dialog.FolderName : null;
    }

    private static string? PickImage()
    {
        var dialog = new OpenFileDialog { Filter = "Images (*.jpg;*.jpeg;*.png)|*.jpg;*.jpeg;*.png" };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    /// <summary>Runs on a thread-pool thread when a second start signals; does nothing before the window exists.</summary>
    private void BringToFront() => Dispatcher.InvokeAsync(() =>
    {
        if (MainWindow is not { } window)
            return;

        if (window.WindowState == WindowState.Minimized)
            window.WindowState = WindowState.Normal;
        window.Activate();
        // Activate alone only flashes the taskbar button when another app is in front; toggling Topmost brings the window up.
        window.Topmost = true;
        window.Topmost = false;
    });
}
