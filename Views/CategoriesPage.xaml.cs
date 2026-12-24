using System.Collections.ObjectModel;
using FileOrganizerPro.Controls;
using FileOrganizerPro.Models;
using FileOrganizerPro.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace FileOrganizerPro.Views;

public sealed partial class CategoriesPage : Page, ILocalizedPage
{
    private static readonly Color[] Palette =
    {
        Color.FromArgb(0xFF, 0x63, 0x66, 0xF1),
        Color.FromArgb(0xFF, 0x8B, 0x5C, 0xF6),
        Color.FromArgb(0xFF, 0x06, 0xB6, 0xD4),
        Color.FromArgb(0xFF, 0x10, 0xB9, 0x81),
        Color.FromArgb(0xFF, 0xF5, 0x9E, 0x0B),
        Color.FromArgb(0xFF, 0xEF, 0x44, 0x44),
        Color.FromArgb(0xFF, 0x3B, 0x82, 0xF6),
        Color.FromArgb(0xFF, 0xEC, 0x48, 0x99),
        Color.FromArgb(0xFF, 0x14, 0xB8, 0xA6),
        Color.FromArgb(0xFF, 0xF9, 0x73, 0x16),
        Color.FromArgb(0xFF, 0x22, 0xD3, 0xEE),
    };

    private readonly AppSettingsStore _settings = App.Settings;
    private readonly ObservableCollection<CategoryItem> _items = new();
    private string? _selected;
    private bool _loading;

    public CategoriesPage()
    {
        InitializeComponent();
        CategoryList.ItemsSource = _items;
        Reload();

        Loaded += (_, _) => ApplyTexts();
    }

    private string Tr(string key) => Loc.Get(key, _settings.Language);

    private string Trf(string key, params (string, object)[] values) =>
        Loc.Format(key, _settings.Language, values);

    public void ApplyTexts()
    {
        FlowDirection = _settings.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

        PageTitle.Text = Tr("category");
        PageSubtitle.Text = Tr("categories_sub");
        ListTitle.Text = Tr("target_directories");
        RemoveText.Text = Tr("remove");
        AddText.Text = Tr("add");
        ResetText.Text = Tr("reset");
        SaveText.Text = Tr("save");
        ExtHint.Text = Tr("ext_desc");
        ChipsLabel.Text = Tr("section_preview");
        NewCategoryBox.PlaceholderText = Tr("category_name");
        ShowSelected();
    }

    // ------------------------------------------------------------- layout

    private void OnViewportSizeChanged(object sender, SizeChangedEventArgs e)
    {
        // MinHeight, never Height: the cards reach the bottom edge of a tall window and the
        // page still scrolls when the window is shorter than the content needs.
        WorkGrid.MinHeight = Math.Max(360, e.NewSize.Height - HeaderBlock.ActualHeight - 48);
    }

    // ------------------------------------------------------------- list

    private void Reload(string? keepSelected = null)
    {
        _loading = true;
        _items.Clear();

        var index = 0;
        foreach (var (name, extensions) in _settings.Formats)
        {
            _items.Add(new CategoryItem(
                name,
                extensions.Count,
                name.Length > 0 ? name[..1].ToUpperInvariant() : "?",
                new SolidColorBrush(Palette[index % Palette.Length])));
            index++;
        }

        ListCount.Text = _items.Count.ToString();
        var wanted = keepSelected ?? _selected;
        CategoryList.SelectedItem = _items.FirstOrDefault(i => i.Name == wanted) ?? _items.FirstOrDefault();
        _selected = (CategoryList.SelectedItem as CategoryItem)?.Name;
        _loading = false;

        ShowSelected();
    }

    private void OnCategorySelected(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        _selected = (CategoryList.SelectedItem as CategoryItem)?.Name;
        ShowSelected();
    }

    private void ShowSelected()
    {
        var hasCategory = _selected is not null && _settings.Formats.ContainsKey(_selected);
        EditorTitle.Text = hasCategory ? _selected! : Tr("no_categories");
        DeleteButton.IsEnabled = hasCategory;
        ExtBox.IsEnabled = hasCategory;
        SaveButton.IsEnabled = hasCategory;

        if (!hasCategory)
        {
            EditorSub.Text = "0";
            _loading = true;
            ExtBox.Text = "";
            _loading = false;
            ShowChips(Array.Empty<string>());
            return;
        }

        var extensions = _settings.Formats[_selected!];
        EditorSub.Text = Trf("extensions_count", ("count", extensions.Count));
        _loading = true;
        ExtBox.Text = string.Join(Environment.NewLine, extensions.Select(Trim));
        _loading = false;
        RefreshChips();
    }

    private static string Trim(string extension) => extension.Trim().TrimStart('.');

    private void RefreshChips()
    {
        ShowChips(_selected is not null && _settings.Formats.TryGetValue(_selected, out var stored)
            ? stored.Select(Trim).ToList()
            : new List<string>());
    }

    private void ShowChips(IReadOnlyList<string> extensions)
    {
        PreviewChips.ItemsSource = extensions;
        ChipsBlock.Visibility = extensions.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private List<string> ParseExtensions() =>
        ExtBox.Text
            .Split(new[] { '\r', '\n', ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(Trim)
            .Where(x => x.Length > 0)
            .Select(x => "." + x.ToLowerInvariant())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    private void OnExtensionsChanged(object sender, TextChangedEventArgs e)
    {
        if (_loading) return;
        var parsed = ParseExtensions();
        ShowChips(parsed);
        EditorSub.Text = Trf("extensions_count", ("count", parsed.Count));
    }

    // ------------------------------------------------------------- actions

    private void OnSaveRules(object sender, RoutedEventArgs e)
    {
        if (_selected is null || !_settings.Formats.ContainsKey(_selected)) return;

        _settings.Formats[_selected] = ParseExtensions();
        _settings.Save();
        Reload(_selected);
        Toast(Tr("success"), Tr("rules_saved"), ToastKind.Success);
    }

    private void OnAddCategory(object sender, RoutedEventArgs e)
    {
        var name = NewCategoryBox.Text.Trim();
        if (name.Length == 0)
        {
            Toast(Tr("error"), Tr("category_name"), ToastKind.Warning);
            return;
        }

        if (_settings.Formats.ContainsKey(name))
        {
            Toast(Tr("error"), Tr("category_exists"), ToastKind.Warning);
            return;
        }

        _settings.Formats[name] = new List<string>();
        _settings.Save();
        NewCategoryBox.Text = "";
        Reload(name);
        Toast(Tr("success"), Tr("rules_saved"), ToastKind.Success);
    }

    private async void OnDeleteCategory(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return;
        var confirmed = await ConfirmAsync(Tr("remove_category"), Trf("delete_category", ("cat", _selected)));
        if (!confirmed) return;

        _settings.Formats.Remove(_selected);
        _settings.Save();
        _selected = null;
        Reload();
        Toast(Tr("success"), Tr("rules_saved"), ToastKind.Info);
    }

    private async void OnResetDefaults(object sender, RoutedEventArgs e)
    {
        var confirmed = await ConfirmAsync(Tr("reset"), Tr("reset_confirm"));
        if (!confirmed) return;

        _settings.ResetFormatsToDefaults();
        _selected = null;
        Reload();
        Toast(Tr("reset_title"), Tr("reset_done"), ToastKind.Success);
    }

    // ------------------------------------------------------------- dialogs

    private async Task<bool> ConfirmAsync(string title, string content)
    {
        var dialog = new ContentDialog
        {
            Title = title,
            Content = content,
            PrimaryButtonText = Tr("yes"),
            SecondaryButtonText = Tr("no"),
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = XamlRoot,
        };
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    private static void Toast(string title, string body, ToastKind kind) =>
        MainWindow.Current?.ShowToast(title, body, kind);
}
