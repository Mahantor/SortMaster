using FileOrganizerPro.Controls;
using FileOrganizerPro.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;

namespace FileOrganizerPro.Views;

public sealed partial class AppearancePage : Page, ILocalizedPage
{
    private static readonly (string Code, string Label)[] Languages =
    {
        ("en", "English"),
        ("fa", "فارسی"),
        ("ar", "العربية"),
    };

    private readonly AppSettingsStore _settings = App.Settings;
    private readonly List<string> _fontFamilies = new();
    private bool _ready;
    private bool _syncing;

    public AppearancePage()
    {
        InitializeComponent();
        LanguageBox.ItemsSource = Languages.Select(l => l.Label).ToList();

        Loaded += (_, _) =>
        {
            ApplyTexts();
            RebuildFontList();
            _ready = true;
        };
    }

    private string Tr(string key) => Loc.Get(key, _settings.Language);

    public void ApplyTexts()
    {
        FlowDirection = _settings.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

        PageTitle.Text = Tr("appearance_title");
        PageSubtitle.Text = Tr("appearance_sub");
        ThemeTitle.Text = Tr("theme_section");
        DarkTitle.Text = Tr("dark_mode");
        DarkDesc.Text = Tr("dark_mode_desc");
        LightTitle.Text = Tr("light_mode");
        LightDesc.Text = Tr("light_mode_desc");
        AutoTitle.Text = Tr("auto_mode");
        AutoDesc.Text = Tr("auto_mode_desc");

        LanguageTitle.Text = Tr("language_section");
        LanguageDesc.Text = Tr("language_desc");
        DirectionText.Text = Tr("direction_hint");
        DirectionBadge.Text = _settings.RightToLeft ? "RTL" : "LTR";

        FontTitle.Text = Tr("font_section");
        FontLabel.Text = Tr("font");
        FontDesc.Text = Tr("font_desc");
        CustomFontLabel.Text = Tr("font_custom");
        PickFontText.Text = Tr("select_font_file");
        RestoreFontText.Text = Tr("font_system");
        FontEyebrow.Text = Tr("section_preview");
        PreviewLarge.Text = Tr("live_preview");
        PreviewBody.Text = Tr("hero_desc");

        SyncThemeCards();
        SyncLanguage();
    }

    // ------------------------------------------------------------- theme

    private void SyncThemeCards()
    {
        _syncing = true;
        RadioButton target = _settings.ThemeMode switch
        {
            "light" => LightCard,
            "auto" => AutoCard,
            _ => DarkCard,
        };
        target.IsChecked = true;
        _syncing = false;
    }

    private void OnThemeChosen(object sender, RoutedEventArgs e)
    {
        if (!_ready || _syncing) return;
        if (sender is not RadioButton { Tag: string mode }) return;

        _settings.ThemeMode = mode;
        MainWindow.Current?.RefreshAppearance();
    }

    // ---------------------------------------------------------- language

    private void SyncLanguage()
    {
        var index = Array.FindIndex(Languages, l => l.Code == _settings.Language);
        _syncing = true;
        LanguageBox.SelectedIndex = Math.Max(0, index);
        _syncing = false;
    }

    private void OnLanguageChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready || _syncing) return;
        var index = LanguageBox.SelectedIndex;
        if (index < 0 || index >= Languages.Length) return;

        _settings.Language = Languages[index].Code;
        _settings.Save();

        MainWindow.Current?.RefreshAppearance();
        ApplyTexts();
        RebuildFontList();
        MainWindow.Current?.ShowToast(Tr("language_section"), Tr("settings_saved"), ToastKind.Success);
    }

    // ------------------------------------------------------------- fonts

    private void RebuildFontList()
    {
        _fontFamilies.Clear();
        _fontFamilies.Add(Tr("font_system"));
        _fontFamilies.AddRange(FontService.InstalledFamilies());
        _fontFamilies.AddRange(FontService.BundledFonts().Select(f => f.Family).Distinct());

        _syncing = true;
        FontBox.ItemsSource = _fontFamilies.ToList();
        CustomFontToggle.IsOn = _settings.UseCustomFont;

        var wanted = _settings.UseCustomFont && !string.IsNullOrWhiteSpace(_settings.FontName)
            ? _settings.FontName
            : Tr("font_system");
        FontBox.SelectedIndex = Math.Max(0, _fontFamilies.IndexOf(wanted));
        _syncing = false;
    }

    private void OnFontChosen(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready || _syncing) return;

        var index = FontBox.SelectedIndex;
        if (index <= 0)
        {
            RestoreDefaultFont();
            return;
        }

        var family = _fontFamilies[index];
        var path = FontService.BundledFonts().FirstOrDefault(f => f.Family == family).Path ?? "";

        _settings.UseCustomFont = true;
        _settings.FontName = family;
        _settings.FontPath = path;
        _settings.Save();

        Report(Loc.Format("font_applied", _settings.Language, ("font", family)));
    }

    private void OnCustomFontToggled(object sender, RoutedEventArgs e)
    {
        if (!_ready || _syncing) return;

        if (!CustomFontToggle.IsOn)
        {
            RestoreDefaultFont();
            return;
        }

        // Turning the toggle back on after "System Default" wiped the name: fall back to the
        // embedded font instead of demanding the user pick a file again.
        if (string.IsNullOrWhiteSpace(_settings.FontName))
        {
            var bundled = FontService.BundledFont();
            if (bundled is not null)
            {
                _settings.FontName = bundled.Value.Family;
                _settings.FontPath = bundled.Value.Path;
            }
        }

        _settings.UseCustomFont = true;
        _settings.Save();
        RebuildFontList();
        if (string.IsNullOrWhiteSpace(_settings.FontName)) _ = PickFontFileAsync();
    }

    private void RestoreDefaultFont()
    {
        FontService.ClearCustomFont();
        RebuildFontList();
        Report(Loc.Format("font_applied", _settings.Language, ("font", Tr("font_system"))));
    }

    private async Task PickFontFileAsync()
    {
        var window = MainWindow.Current;
        if (window is null) return;

        var picker = new FileOpenPicker();
        foreach (var filter in new[] { ".ttf", ".otf", ".ttc" }) picker.FileTypeFilter.Add(filter);
        WinRT.Interop.InitializeWithWindow.Initialize(picker, window.Hwnd);

        var file = await picker.PickSingleFileAsync();
        if (file is null) return;

        var (ok, message) = FontService.InstallCustomFont(file.Path);
        RebuildFontList();
        Report(message, ok ? ToastKind.Success : ToastKind.Error);
    }

    private void OnPickFontFile(object sender, RoutedEventArgs e) => _ = PickFontFileAsync();

    private void OnRestoreFont(object sender, RoutedEventArgs e) => RestoreDefaultFont();

    private void Report(string message, ToastKind kind = ToastKind.Info)
    {
        MainWindow.Current?.RefreshAppearance();
        MainWindow.Current?.ShowToast(Tr("font_section"), message, kind);
    }
}
