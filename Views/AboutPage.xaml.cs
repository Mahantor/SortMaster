using FileOrganizerPro.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace FileOrganizerPro.Views;

public sealed partial class AboutPage : Page, ILocalizedPage
{
    private readonly AppSettingsStore _settings = App.Settings;

    public AboutPage()
    {
        InitializeComponent();
        Loaded += (_, _) => ApplyTexts();

        if (App.BrandPicture is { } logo)
        {
            AboutLogo.Source = logo;
            AboutLogo.Visibility = Visibility.Visible;
        }
    }

    private string Tr(string key) => Loc.Get(key, _settings.Language);

    public void ApplyTexts()
    {
        FlowDirection = _settings.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

        IdentityBadge.Text = Tr("brand_sub");
        IdentityTitle.Text = Tr("brand_title");
        IdentityVersion.Text = Tr("version");
        FeaturesTitle.Text = Tr("features_title");
        DetailsTitle.Text = Tr("engine_section");
        ShortcutsTitle.Text = Tr("shortcuts_section");
        CreditText.Text = Tr("hero_desc");
        CreditRight.Text = $"{Tr("app_title")} · 2026";

        FeatureList.ItemsSource = Tr("features")
            .Split('\n')
            .Select(line => line.TrimStart('•', ' ').Trim())
            .Where(line => line.Length > 0)
            .ToList();

        // KeyValuePair is bound by the page's own templates, so the theme brushes come from
        // XAML; building these rows in code resolved them against the app theme instead.
        InfoList.ItemsSource = new[]
        {
            Row(Tr("runtime"), Environment.Version.ToString()),
            Row(Tr("app_version"), "11.0"),
            Row(Tr("stats_categories"), _settings.Formats.Count.ToString()),
            Row(Tr("detect_duplicates"), "SHA-256"),
            Row(Tr("scan_scope"), Tr("scan_scope_value")),
            Row(Tr("flatten_to_root"), _settings.FlattenToRoot ? Tr("on") : Tr("off")),
            Row(Tr("language"), _settings.Language.ToUpperInvariant()),
            Row(Tr("recent"), _settings.RecentFolders.Count.ToString()),
        };

        ShortcutList.ItemsSource = new[]
        {
            Row("Ctrl + O", Tr("browse")),
            Row("Ctrl + S", Tr("start_btn")),
            Row("Ctrl + Z", Tr("undo")),
            Row("Del / Drop", Tr("drop_zone_title")),
        };
    }

    private static KeyValuePair<string, string> Row(string label, string value) =>
        new(label, value);
}
