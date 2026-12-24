using System;
using System.IO;
using FileOrganizerPro.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace FileOrganizerPro;

public partial class App : Application
{
    private MainWindow? _window;

    public static AppSettingsStore Settings { get; private set; } = null!;

    /// <summary>The app's own picture, read from the file that also feeds the shell icon, so the
    /// title bar, the sidebar, the About card and the shortcut can never show four different marks.</summary>
    public static ImageSource? BrandPicture { get; } = LoadBrandPicture();

    private static ImageSource? LoadBrandPicture()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "app.png");
        try
        {
            return File.Exists(path) ? new BitmapImage(new Uri(path)) : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    public App()
    {
        InitializeComponent();
        Settings = AppSettingsStore.Load();
        UnhandledException += OnUnhandled;
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        // Application.Resources is not reachable until the app is launched.
        ThemeService.Initialize();
        _window = new MainWindow();
        _window.Activate();
    }

    public static string Tr(string key) => Loc.Get(key, Settings.Language);

    public static string Trf(string key, params (string, object)[] values) =>
        Loc.Format(key, Settings.Language, values);

    private static void OnUnhandled(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(AppSettingsStore.DataDir);
            File.AppendAllText(
                Path.Combine(AppSettingsStore.DataDir, "crash.log"),
                $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {e.Message}{Environment.NewLine}{e.Exception}{Environment.NewLine}{Environment.NewLine}");
            e.Handled = true;
        }
        catch (IOException)
        {
            // A crash logger must never crash.
        }
    }
}
