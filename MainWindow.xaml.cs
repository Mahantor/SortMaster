using System.ComponentModel;
using System.IO;
using System.Numerics;
using FileOrganizerPro.Controls;
using FileOrganizerPro.Services;
using FileOrganizerPro.Views;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics;
using Windows.UI;
using WinUIEx;
using VirtualKey = Windows.System.VirtualKey;

namespace FileOrganizerPro;

public enum ToastKind { Info, Success, Warning, Error }

/// <summary>
/// Application shell: extended title bar, Mica backdrop, sidebar navigation over
/// four cached pages, engine status card, toast layer and global re-theming.
/// </summary>
public sealed partial class MainWindow : Window
{
    /// <summary>The size the user sees and measures, i.e. DWM's extended frame bounds.</summary>
    private const int VisibleWidth = 1372;
    private const int VisibleHeight = 674;

    /// <summary>AppWindow.Resize counts the invisible resize border too: 7 px on the left, right
    /// and bottom, none on top. Requesting the visible numbers leaves the window 14 px narrow.</summary>
    private const int FrameBorder = 7;
    private const int PreferredWidth = VisibleWidth + FrameBorder * 2;
    private const int PreferredHeight = VisibleHeight + FrameBorder;

    public IntPtr Hwnd { get; }
    public static new MainWindow? Current { get; private set; }

    private DispatcherQueueTimer? _toastTimer;
    private DispatcherQueueTimer? _toastOutTimer;
    private int _toastGeneration;
    private int _toastOutGeneration;
    private bool _ready;
    private bool _busy;

    private HomePage? _home;
    private CategoriesPage? _categoriesPage;
    private AppearancePage? _appearancePage;
    private AboutPage? _aboutPage;
    private Page? _current;
    private TrayIcon? _tray;
    private bool _hiddenToTray;

    public MainWindow()
    {
        InitializeComponent();
        Current = this;
        Hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        SizeAndCenter();

        if (MicaController.IsSupported())
        {
            try
            {
                SystemBackdrop = (Microsoft.UI.Xaml.Media.SystemBackdrop)(object)new MicaController();
            }
            catch (InvalidCastException)
            {
                SystemBackdrop = null;
            }
            catch (InvalidOperationException)
            {
                SystemBackdrop = null;
            }
        }

        ApplyTheme();
        ApplyShellTexts();
        App.Settings.PropertyChanged += OnSettingsPropertyChanged;

        NavHome.IsChecked = true;
        _ready = true;
        GoTo(typeof(HomePage));
        SetupTray();
    }

    // ---------------------------------------------------------------- tray

    private void SetupTray()
    {
        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico");
        try
        {
            if (File.Exists(iconPath)) this.SetIcon(iconPath);
        }
        catch (Exception)
        {
            // A missing icon only costs us the branded taskbar picture.
        }

        // The same artwork the shell shows, so the sidebar and the shortcut cannot drift apart.
        if (App.BrandPicture is { } logo)
        {
            BrandLogo.Source = logo;
            BrandLogo.Visibility = Visibility.Visible;
            BrandTile.Background = new SolidColorBrush(Colors.Transparent);

            TitleLogo.Source = logo;
            TitleLogo.Visibility = Visibility.Visible;
            TitleTile.Background = new SolidColorBrush(Colors.Transparent);
        }

        try
        {
            _tray = new TrayIcon(1, iconPath, Loc.Get("app_title", App.Settings.Language));
            _tray.LeftDoubleClick += (_, _) => ShowFromTray();
            _tray.ContextMenu += OnTrayContextMenu;
        }
        catch (Exception)
        {
            _tray = null;
        }

        Closed += (_, _) =>
        {
            _tray?.Dispose();
            _tray = null;
        };
    }

    private void OnTrayContextMenu(object? sender, TrayIconEventArgs args)
    {
        var language = App.Settings.Language;
        var menu = new MenuFlyout();
        menu.Items.Add(TrayItem(Loc.Get("show_hide", language), ToggleFromTray));
        menu.Items.Add(TrayItem(Loc.Get("restore", language), ShowFromTray));
        menu.Items.Add(new MenuFlyoutSeparator());
        menu.Items.Add(TrayItem(Loc.Get("quit", language), Quit));
        args.Flyout = menu;
    }

    private static MenuFlyoutItem TrayItem(string text, Action action)
    {
        var item = new MenuFlyoutItem { Text = text };
        item.Click += (_, _) => action();
        return item;
    }

    private void ShowFromTray()
    {
        if (_hiddenToTray)
        {
            AppWindow.Show();
            _hiddenToTray = false;
        }
        Activate();
    }

    private void ToggleFromTray()
    {
        if (_hiddenToTray)
        {
            ShowFromTray();
            return;
        }
        AppWindow.Hide();
        _hiddenToTray = true;
    }

    private static void Quit() => Application.Current.Exit();

    private void SizeAndCenter()
    {
        // Resize() wider than the screen does not fail - it silently cuts the window down to
        // whatever fits right of its CURRENT left edge, and the shell picks that edge. Clamp to
        // the work area first so the centring maths below works with the size actually applied.
        int w = PreferredWidth, h = PreferredHeight;
        try
        {
            var work = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
            w = Math.Min(w, work.Width);
            h = Math.Min(h, work.Height);
            AppWindow.Resize(new SizeInt32(w, h));
            AppWindow.Move(new PointInt32(work.X + (work.Width - w) / 2,
                                          work.Y + (work.Height - h) / 2));
        }
        catch (Exception)
        {
            AppWindow.Resize(new SizeInt32(w, h));
            AppWindow.Move(new PointInt32(80, 60));
        }
    }

    // ---------------------------------------------------------------- theme

    public void ApplyTheme()
    {
        ThemeService.Apply(App.Settings, RootHost, RootPage);
        ApplyCaptionColors();
    }

    /// <summary>Font settings can change from the picker, the combo, the toggle or the
    /// "System Default" button; reacting here means none of them has to remember to refresh.</summary>
    private void OnSettingsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AppSettingsStore.UseCustomFont)
            or nameof(AppSettingsStore.FontName)
            or nameof(AppSettingsStore.FontPath))
            ThemeService.ApplyFont(App.Settings, RootPage);
    }

    private void ApplyCaptionColors()
    {
        try
        {
            if (!AppWindowTitleBar.IsCustomizationSupported()) return;
            var bar = AppWindow.TitleBar;
            var dark = ThemeService.IsDark;
            bar.ButtonForegroundColor = dark ? Color.FromArgb(0xFF, 0xE8, 0xE8, 0xF0) : Color.FromArgb(0xFF, 0x1A, 0x1A, 0x25);
            bar.ButtonHoverForegroundColor = dark ? Colors.White : Color.FromArgb(0xFF, 0x0A, 0x0A, 0x0F);
            bar.ButtonHoverBackgroundColor = dark ? Color.FromArgb(0x1F, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x14, 0x00, 0x00, 0x00);
            bar.ButtonPressedBackgroundColor = dark ? Color.FromArgb(0x14, 0x00, 0x00, 0x00) : Color.FromArgb(0x0A, 0x00, 0x00, 0x00);
            bar.ButtonBackgroundColor = Colors.Transparent;
            bar.ButtonInactiveBackgroundColor = Colors.Transparent;
            bar.InactiveBackgroundColor = Colors.Transparent;
        }
        catch (NotSupportedException)
        {
            // Older builds keep the system-drawn caption.
        }
    }

    // --------------------------------------------------------- localisation

    public void ApplyShellTexts()
    {
        var settings = App.Settings;
        RootHost.FlowDirection = settings.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        // The system caption buttons stay on the physical right, so the title bar
        // content is kept left aligned in both writing directions.
        AppTitleBar.FlowDirection = FlowDirection.LeftToRight;
        AppTitleBar.Padding = new Thickness(16, 0, 0, 0);

        // The OS-visible name (caption, taskbar, Alt+Tab) is the product name in every locale,
        // not the two-part brand lockup that the sidebar uses.
        Title = App.Tr("app_title");
        TitleText.Text = App.Tr("brand_title");
        TitleBadge.Text = App.Tr("brand_sub");
        BrandSub.Text = App.Tr("brand_sub");
        Search.PlaceholderText = App.Tr("search_ph");

        NavHome.Content = App.Tr("home");
        NavCategories.Content = App.Tr("category");
        NavAppearance.Content = App.Tr("appearance");
        NavAbout.Content = App.Tr("about");

        EngineChip.Text = "v11.0";
        StatusText.Text = App.Tr(_busy ? "running" : "standby");

        foreach (var page in LivePages()) page.ApplyTexts();
    }

    /// <summary>Called by the appearance page after any visual setting changed.</summary>
    public void RefreshAppearance()
    {
        ApplyTheme();
        ApplyShellTexts();
    }

    private IEnumerable<ILocalizedPage> LivePages()
    {
        if (_home is not null) yield return _home;
        if (_categoriesPage is not null) yield return _categoriesPage;
        if (_appearancePage is not null) yield return _appearancePage;
        if (_aboutPage is not null) yield return _aboutPage;
    }

    // ------------------------------------------------------------ navigation

    private void OnNavChecked(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;

        if (ReferenceEquals(sender, NavCategories)) GoTo(typeof(CategoriesPage));
        else if (ReferenceEquals(sender, NavAppearance)) GoTo(typeof(AppearancePage));
        else if (ReferenceEquals(sender, NavAbout)) GoTo(typeof(AboutPage));
        else GoTo(typeof(HomePage));
    }

    public void GoTo(Type pageType)
    {
        if (_current?.GetType() == pageType) return;

        Page page = _current = pageType switch
        {
            _ when pageType == typeof(CategoriesPage) => _categoriesPage ??= new CategoriesPage(),
            _ when pageType == typeof(AppearancePage) => _appearancePage ??= new AppearancePage(),
            _ when pageType == typeof(AboutPage) => _aboutPage ??= new AboutPage(),
            _ => _home ??= new HomePage(),
        };

        SyncNavButtons(pageType);
        RootPage.Content = page;
        if (page is ILocalizedPage localized) localized.ApplyTexts();
    }

    /// <summary>Shows the dry-run preview. It is not a nav target, so the rail is cleared.</summary>
    public void ShowPreview(PreviewPlan plan)
    {
        var page = new PreviewPage();
        _current = page;
        ClearNavButtons();
        RootPage.Content = page;
        page.Load(plan);
        page.ApplyTexts();
    }

    /// <summary>Leaves the preview. A null request means the user discarded the plan.</summary>
    public void LeavePreview(OrganizeRequest? request)
    {
        _current = null;
        GoTo(typeof(HomePage));
        if (request is null)
        {
            ShowToast(Loc.Get("preview_title", App.Settings.Language),
                Loc.Get("preview_cancelled", App.Settings.Language), ToastKind.Info);
            return;
        }

        Home?.RunForReal(request.SourcePath);
    }

    private void ClearNavButtons()
    {
        _ready = false;
        NavHome.IsChecked = NavCategories.IsChecked = NavAppearance.IsChecked = NavAbout.IsChecked = false;
        _ready = true;
    }

    private void SyncNavButtons(Type pageType)
    {
        var radio = pageType switch
        {
            _ when pageType == typeof(CategoriesPage) => NavCategories,
            _ when pageType == typeof(AppearancePage) => NavAppearance,
            _ when pageType == typeof(AboutPage) => NavAbout,
            _ => NavHome,
        };
        if (radio.IsChecked == true) return;
        _ready = false;
        radio.IsChecked = true;
        _ready = true;
    }

    public HomePage? Home => _home;

    // ---------------------------------------------------------------- search

    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        var query = Search.Text.Trim();
        var hits = query.Length == 0
            ? new List<string>()
            : BuildSuggestions(query).ToList();
        SuggestList.ItemsSource = hits;
        SuggestCard.Visibility = hits.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnSearchKeyDown(object sender, KeyRoutedEventArgs e)
    {
        switch (e.Key)
        {
            case VirtualKey.Escape:
                Search.Text = "";
                e.Handled = true;
                break;
            case VirtualKey.Enter:
                if (SuggestList.ItemsSource is IReadOnlyList<string> hits && hits.Count > 0)
                {
                    Choose(hits[0]);
                    e.Handled = true;
                }
                break;
        }
    }

    private void OnSuggestChosen(object sender, SelectionChangedEventArgs e)
    {
        if (SuggestList.SelectedItem is not string value) return;
        // Deselect so picking the same row again after a new query still raises the event.
        SuggestList.SelectedItem = null;
        Choose(value);
    }

    private void Choose(string value)
    {
        var payload = value.Length > 2 ? value[2..] : value;

        if (Directory.Exists(payload))
        {
            GoTo(typeof(HomePage));
            Home?.SetTargetPath(payload);
        }
        else if (App.Settings.Formats.ContainsKey(payload)) GoTo(typeof(CategoriesPage));
        else if (payload == App.Tr("category")) GoTo(typeof(CategoriesPage));
        else if (payload == App.Tr("appearance")) GoTo(typeof(AppearancePage));
        else if (payload == App.Tr("about")) GoTo(typeof(AboutPage));

        Search.Text = "";
    }

    private IEnumerable<string> BuildSuggestions(string query)
    {
        foreach (var key in new[] { "home", "category", "appearance", "about" })
        {
            var text = App.Tr(key);
            if (text.Contains(query, StringComparison.OrdinalIgnoreCase))
                yield return "⌖  " + text;
        }

        foreach (var category in App.Settings.Formats.Keys)
        {
            if (category.Contains(query, StringComparison.OrdinalIgnoreCase))
                yield return "▤  " + category;
        }

        foreach (var folder in App.Settings.RecentFolders)
        {
            if (folder.Contains(query, StringComparison.OrdinalIgnoreCase))
                yield return "▦  " + folder;
        }
    }

    // --------------------------------------------------------- engine status

    public void SetEngineBusy(bool busy, int percent = 0, string? status = null)
    {
        _busy = busy;
        StatusDot.Fill = new SolidColorBrush(busy
            ? Color.FromArgb(0xFF, 0xF5, 0x9E, 0x0B)
            : Color.FromArgb(0xFF, 0x10, 0xB9, 0x81));
        StatusText.Text = status ?? App.Tr(busy ? "running" : "standby");
        EngineLoad.IsIndeterminate = false;
        EngineLoad.Value = percent;
        // Only a live engine is worth a gauge: the completion call (busy=false) puts the bar away again.
        EngineGauge.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
    }

    public void SetEngineIndeterminate(bool busy)
    {
        _busy = busy;
        StatusDot.Fill = new SolidColorBrush(Color.FromArgb(0xFF, 0x63, 0x66, 0xF1));
        StatusText.Text = App.Tr("running");
        EngineLoad.IsIndeterminate = busy;
        EngineGauge.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
    }

    // ------------------------------------------------------------------ toast

    public void ShowToast(string title, string body, ToastKind kind = ToastKind.Success)
    {
        var (accent, soft, glyph) = kind switch
        {
            ToastKind.Error => (Color.FromArgb(0xFF, 0xEF, 0x44, 0x44), Color.FromArgb(0x2E, 0xEF, 0x44, 0x44), "\uEA39"),
            ToastKind.Warning => (Color.FromArgb(0xFF, 0xF5, 0x9E, 0x0B), Color.FromArgb(0x2E, 0xF5, 0x9E, 0x0B), "\uE7BA"),
            ToastKind.Info => (Color.FromArgb(0xFF, 0x3B, 0x82, 0xF6), Color.FromArgb(0x2E, 0x3B, 0x82, 0xF6), "\uE946"),
            _ => (Color.FromArgb(0xFF, 0x10, 0xB9, 0x81), Color.FromArgb(0x2E, 0x10, 0xB9, 0x81), "\uE73E"),
        };

        ToastIcon.Glyph = glyph;
        ToastIcon.Foreground = new SolidColorBrush(accent);
        ToastIconHolder.Background = new SolidColorBrush(soft);
        ToastTitle.Text = title;
        ToastTitle.Foreground = new SolidColorBrush(accent);
        ToastBody.Text = body;
        Toast.BorderBrush = new SolidColorBrush(Color.FromArgb(0x66, accent.R, accent.G, accent.B));
        Toast.Visibility = Visibility.Visible;
        _toastGeneration++;

        var visual = ElementCompositionPreview.GetElementVisual(Toast);
        var compositor = visual.Compositor;
        var ease = compositor.CreateCubicBezierEasingFunction(new Vector2(0.16f, 1f), new Vector2(0.3f, 1f));
        Fade(visual, compositor, 1f, ease, 200);
        Slide(visual, compositor, Vector3.Zero, ease, 240);

        _toastTimer ??= DispatcherQueue.CreateTimer();
        _toastTimer.Interval = TimeSpan.FromMilliseconds(4200);
        _toastTimer.IsRepeating = false;
        _toastTimer.Tick -= OnToastElapsed;
        _toastTimer.Tick += OnToastElapsed;
        _toastTimer.Start();
    }

    private void OnToastElapsed(DispatcherQueueTimer sender, object args) => HideToast();

    private void HideToast()
    {
        if (Toast.Visibility != Visibility.Visible) return;

        var visual = ElementCompositionPreview.GetElementVisual(Toast);
        var compositor = visual.Compositor;
        var ease = compositor.CreateCubicBezierEasingFunction(new Vector2(0.4f, 0f), new Vector2(1f, 1f));
        Fade(visual, compositor, 0f, ease, 220);
        Slide(visual, compositor, new Vector3(0, 14, 0), ease, 220);

        // Collapsing straight away used to cut the exit animation off before a single frame drew.
        _toastOutGeneration = _toastGeneration;
        _toastOutTimer ??= DispatcherQueue.CreateTimer();
        _toastOutTimer.Interval = TimeSpan.FromMilliseconds(240);
        _toastOutTimer.IsRepeating = false;
        _toastOutTimer.Tick -= OnToastOutElapsed;
        _toastOutTimer.Tick += OnToastOutElapsed;
        _toastOutTimer.Start();
    }

    // Hide the toast only if no newer toast took over while it was fading out.
    private void OnToastOutElapsed(DispatcherQueueTimer sender, object args)
    {
        if (_toastOutGeneration == _toastGeneration) Toast.Visibility = Visibility.Collapsed;
    }

    private static void Fade(Visual visual, Compositor compositor, float to, CompositionEasingFunction ease, int ms)
    {
        var animation = compositor.CreateScalarKeyFrameAnimation();
        animation.InsertKeyFrame(0f, visual.Opacity, ease);
        animation.InsertKeyFrame(1f, to, ease);
        animation.Duration = TimeSpan.FromMilliseconds(ms);
        visual.StartAnimation(nameof(Visual.Opacity), animation);
    }

    private static void Slide(Visual visual, Compositor compositor, Vector3 to, CompositionEasingFunction ease, int ms)
    {
        var animation = compositor.CreateVector3KeyFrameAnimation();
        animation.InsertKeyFrame(0f, visual.Offset, ease);
        animation.InsertKeyFrame(1f, to, ease);
        animation.Duration = TimeSpan.FromMilliseconds(ms);
        visual.StartAnimation(nameof(Visual.Offset), animation);
    }
}
